using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>S01.14, S01.20 and the role endpoints: list, create, update, duplicate, delete, system role protection.</summary>
[Collection(ApiCollection.Name)]
public sealed class RoleManagementTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static object Body(JsonElement role, string? name = null, string[]? permissions = null) => new
    {
        name = name ?? role.GetProperty("name").GetString(),
        nameEn = role.GetProperty("nameEn").GetString(),
        description = role.GetProperty("description").GetString(),
        color = role.GetProperty("color").GetString(),
        permissions = permissions ?? role.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray(),
    };

    [Fact]
    public async Task S01_14_the_system_role_cannot_be_deleted_and_a_role_with_members_needs_a_replacement_which_receives_them_in_one_transaction()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var ownerRole = await IdentityApi.RoleIdAsync(factory, "owner");
        var salesRole = await IdentityApi.RoleIdAsync(factory, "sales");
        var viewerRole = await IdentityApi.RoleIdAsync(factory, "viewer");

        var system = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/roles/{ownerRole}", await IdentityApi.EtagAsync(owner, $"/api/v1/roles/{ownerRole}"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, system.StatusCode);
        Assert.Equal("Role.SystemRoleLocked", await IdentityApi.CodeAsync(system));

        var url = $"/api/v1/roles/{salesRole}";
        var bare = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, await IdentityApi.EtagAsync(owner, url));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bare.StatusCode);
        Assert.Equal("Role.ReassignRequired", await IdentityApi.CodeAsync(bare));

        var moved = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{url}?reassignTo={viewerRole}", await IdentityApi.EtagAsync(owner, url));
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);

        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM identity.roles WHERE id = '{salesRole}'"));
        Assert.Equal(3, await factory.CountAsync(
            $"SELECT count(*) FROM identity.users WHERE role_id = '{viewerRole}' AND email IN ('noura@rawaq.example', 'yousef@rawaq.example', 'turki@rawaq.example')"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'role.delete' AND category = 'security'"));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM identity.role_permissions WHERE role_id = '{salesRole}'"));
    }

    [Fact]
    public async Task S01_14_the_replacement_must_exist_and_differ_from_the_deleted_role()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");
        var url = $"/api/v1/roles/{sales}";

        var self = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{url}?reassignTo={sales}", await IdentityApi.EtagAsync(owner, url));
        var ghost = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{url}?reassignTo={Guid.NewGuid()}", await IdentityApi.EtagAsync(owner, url));

        Assert.Equal("Role.ReassignInvalid", await IdentityApi.CodeAsync(self));
        Assert.Equal("Role.ReassignInvalid", await IdentityApi.CodeAsync(ghost));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.roles WHERE id = '{sales}'"));
    }

    [Fact]
    public async Task S01_14_an_empty_role_deletes_without_a_replacement()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var created = await owner.PostAsJsonAsync("/api/v1/roles", new { name = "دور فارغ", nameEn = "Empty", description = "", color = "#445566", permissions = new[] { "orders.view" } });
        var id = (await IdentityApi.JsonAsync(created)).GetProperty("id").GetGuid();

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/roles/{id}", await IdentityApi.EtagAsync(owner, $"/api/v1/roles/{id}"));

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/roles/{id}")).StatusCode);
    }

    [Fact]
    public async Task S01_20_the_role_list_is_cached_then_fresh_after_an_edit_on_this_instance_and_on_another_through_the_backplane()
    {
        await using var other = factory.CreateHost();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var onOther = IdentityApi.WithToken(factory, (await IdentityApi.LoginAsync(factory.CreateBareClient(), IdentityApi.OwnerEmail)).AccessToken!, other);
        var salesId = await IdentityApi.RoleIdAsync(factory, "sales");

        var first = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/roles"));
        await onOther.GetAsync("/api/v1/roles");

        // Behind the API's back: both instances keep answering from the cache.
        await factory.ExecuteAsync($"UPDATE identity.roles SET description = 'تعديل مباشر' WHERE code = 'viewer'");
        var cachedHere = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/roles"));
        Assert.Equal(first.ToString(), cachedHere.ToString());

        var sales = first.EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == salesId);
        var update = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/roles/{salesId}", await IdentityApi.EtagAsync(owner, $"/api/v1/roles/{salesId}"), Body(sales, name: "مبيعات الجديد"));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var here = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/roles"));
        Assert.Contains(here.EnumerateArray(), r => r.GetProperty("name").GetString() == "مبيعات الجديد");
        Assert.Contains(here.EnumerateArray(), r => r.GetProperty("description").GetString() == "تعديل مباشر");

        JsonElement there = default;
        for (var i = 0; i < 20; i++)
        {
            there = await IdentityApi.JsonAsync(await onOther.GetAsync("/api/v1/roles"));
            if (there.EnumerateArray().Any(r => r.GetProperty("name").GetString() == "مبيعات الجديد"))
            {
                break;
            }

            await Task.Delay(100);
        }

        Assert.Contains(there.EnumerateArray(), r => r.GetProperty("name").GetString() == "مبيعات الجديد");
    }

    [Fact]
    public async Task The_role_list_has_the_seeded_roles_with_permissions_member_counts_and_versions()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var roles = (await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/roles"))).EnumerateArray().ToList();

        Assert.Equal(Rawaq.Infrastructure.Seeding.SeedRoleCatalog.Roles.Count, roles.Count);
        Assert.Equal("owner", roles[0].GetProperty("code").GetString());
        Assert.True(roles[0].GetProperty("system").GetBoolean());
        Assert.Equal(108, roles[0].GetProperty("permissions").GetArrayLength());
        Assert.Equal(1, roles[0].GetProperty("memberCount").GetInt32());
        Assert.Equal(3, roles.Single(r => r.GetProperty("code").GetString() == "sales").GetProperty("memberCount").GetInt32());
        Assert.All(roles, r => Assert.True(r.GetProperty("version").GetUInt32() > 0));
    }

    [Fact]
    public async Task Creating_a_role_makes_a_code_from_the_english_name_and_a_taken_name_is_409()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var body = new { name = "مشرف المخزن", nameEn = "Store Supervisor", description = "وصف", color = "#112233", permissions = new[] { "stock.view", "stock.edit", "stock.view" } };

        var created = await owner.PostAsJsonAsync("/api/v1/roles", body);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.ETag);
        var role = await IdentityApi.JsonAsync(created);
        Assert.Equal("store-supervisor", role.GetProperty("code").GetString());
        Assert.False(role.GetProperty("system").GetBoolean());
        Assert.Equal(["stock.view", "stock.edit"], role.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray());
        Assert.Equal($"/api/v1/roles/{role.GetProperty("id").GetGuid()}", created.Headers.Location!.OriginalString);

        var again = await owner.PostAsJsonAsync("/api/v1/roles", new { name = "مشاهد", nameEn = "Viewer 2", description = "", color = "#112233", permissions = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Role.NameTaken", await IdentityApi.CodeAsync(again));
    }

    [Fact]
    public async Task A_role_name_is_unique_ignoring_case()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await owner.PostAsJsonAsync("/api/v1/roles", new { name = "Quality Lead", nameEn = "Quality Lead", description = "", color = "#112233", permissions = Array.Empty<string>() });

        var duplicate = await owner.PostAsJsonAsync("/api/v1/roles", new { name = "quality lead", nameEn = "Other", description = "", color = "#112233", permissions = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("Role.NameTaken", await IdentityApi.CodeAsync(duplicate));
    }

    [Fact]
    public async Task Role_input_is_validated_unknown_permissions_a_bad_color_and_a_missing_name_are_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var unknown = await owner.PostAsJsonAsync("/api/v1/roles", new { name = "x", nameEn = "x", description = "", color = "#112233", permissions = new[] { "orders.fly" } });
        var color = await owner.PostAsJsonAsync("/api/v1/roles", new { name = "x", nameEn = "x", description = "", color = "red", permissions = Array.Empty<string>() });
        var empty = await owner.PostAsJsonAsync("/api/v1/roles", new { name = "", nameEn = "x", description = "", color = "#112233", permissions = Array.Empty<string>() });

        foreach (var response in new[] { unknown, color, empty })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Validation", await IdentityApi.CodeAsync(response));
        }
    }

    [Fact]
    public async Task Updating_a_role_changes_its_permissions_touches_the_etag_and_audits_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var factoryRole = await IdentityApi.RoleIdAsync(factory, "factory");
        var url = $"/api/v1/roles/{factoryRole}";
        var role = await IdentityApi.JsonAsync(await owner.GetAsync(url));
        var etag = await IdentityApi.EtagAsync(owner, url);

        var update = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, etag, Body(role, permissions: ["stock.view", "orders.view"]));

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.NotEqual(etag, update.Headers.ETag!.ToString());
        Assert.Equal(["orders.view", "stock.view"], (await IdentityApi.JsonAsync(update)).GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray());
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM identity.role_permissions WHERE role_id = '{factoryRole}'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'role.update' AND category = 'security'"));

        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, etag, Body(role));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [Fact]
    public async Task The_system_role_keeps_every_permission_but_its_name_description_and_color_can_change()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var ownerRole = await IdentityApi.RoleIdAsync(factory, "owner");
        var url = $"/api/v1/roles/{ownerRole}";
        var role = await IdentityApi.JsonAsync(await owner.GetAsync(url));

        var fewer = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, await IdentityApi.EtagAsync(owner, url), Body(role, permissions: ["orders.view"]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fewer.StatusCode);
        Assert.Equal("Role.SystemRoleLocked", await IdentityApi.CodeAsync(fewer));

        var renamed = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, await IdentityApi.EtagAsync(owner, url), Body(role, name: "المالك الأعلى"));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(108, (await IdentityApi.JsonAsync(renamed)).GetProperty("permissions").GetArrayLength());
    }

    [Fact]
    public async Task Duplicating_a_role_copies_its_permissions_with_a_copy_suffix_and_never_makes_a_system_role()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");
        var ownerRole = await IdentityApi.RoleIdAsync(factory, "owner");

        var copy = await owner.PostAsync($"/api/v1/roles/{sales}/duplicate", null);
        var second = await owner.PostAsync($"/api/v1/roles/{sales}/duplicate", null);
        var ownerCopy = await owner.PostAsync($"/api/v1/roles/{ownerRole}/duplicate", null);

        Assert.Equal(HttpStatusCode.Created, copy.StatusCode);
        var body = await IdentityApi.JsonAsync(copy);
        Assert.Equal("مبيعات (نسخة)", body.GetProperty("name").GetString());
        Assert.False(body.GetProperty("system").GetBoolean());
        Assert.Equal(19, body.GetProperty("permissions").GetArrayLength());
        Assert.Equal(0, body.GetProperty("memberCount").GetInt32());
        Assert.Equal("مبيعات (نسخة 2)", (await IdentityApi.JsonAsync(second)).GetProperty("name").GetString());
        var system = await IdentityApi.JsonAsync(ownerCopy);
        Assert.False(system.GetProperty("system").GetBoolean());
        Assert.Equal(108, system.GetProperty("permissions").GetArrayLength());
    }

    [Fact]
    public async Task A_role_edit_needs_users_approve_and_users_view_is_not_enough()
    {
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");
        var url = $"/api/v1/roles/{sales}";
        var role = await IdentityApi.JsonAsync(await fahad.GetAsync(url));

        var update = await IdentityApi.SendAsync(fahad, HttpMethod.Put, url, await IdentityApi.EtagAsync(fahad, url), Body(role));
        var delete = await IdentityApi.SendAsync(fahad, HttpMethod.Delete, url, await IdentityApi.EtagAsync(fahad, url));
        var duplicate = await fahad.PostAsync($"{url}/duplicate", null);

        foreach (var response in new[] { update, delete, duplicate })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task A_role_change_without_if_match_is_428()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var sales = await IdentityApi.RoleIdAsync(factory, "sales");
        var role = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/roles/{sales}"));

        var update = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/roles/{sales}", null, Body(role));
        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/roles/{sales}", null);

        Assert.Equal((HttpStatusCode)428, update.StatusCode);
        Assert.Equal((HttpStatusCode)428, delete.StatusCode);
    }
}
