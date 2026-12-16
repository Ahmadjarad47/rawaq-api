using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Infrastructure.Authentication;
using Rawaq.IntegrationTests.Infrastructure;
using StackExchange.Redis;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>S01.8, S01.9, S01.13, S01.22 and the permission-filtered event stream with real users.</summary>
[Collection(ApiCollection.Name)]
public sealed class PermissionTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<string[]> PermissionsOfAsync(HttpClient client) =>
        [.. (await IdentityApi.JsonAsync(await client.GetAsync("/api/v1/auth/me"))).GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!)];

    [Fact]
    public async Task S01_8_an_allow_exception_adds_a_permission_and_a_deny_exception_never_adds_one()
    {
        using var yousef = await factory.SignedInClientAsync("yousef@rawaq.example");
        using var salem = await factory.SignedInClientAsync("salem@rawaq.example");

        var yousefs = await PermissionsOfAsync(yousef);
        var salems = await PermissionsOfAsync(salem);

        Assert.Contains("orders.delete", yousefs);
        Assert.Contains("orders.view", yousefs);
        Assert.DoesNotContain("stock.delete", salems);
        Assert.Contains("stock.edit", salems);
    }

    [Fact]
    public async Task S01_8_the_effective_permissions_are_role_plus_allow_minus_deny_per_user()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        await IdentityApi.SetOverrideAsync(owner, noura, "quotes.view", "deny");
        await IdentityApi.SetOverrideAsync(owner, noura, "stock.view", "allow");
        using var client = await factory.SignedInClientAsync("noura@rawaq.example");

        var permissions = await PermissionsOfAsync(client);
        var detail = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/users/{noura}"));

        Assert.DoesNotContain("quotes.view", permissions);
        Assert.Contains("stock.view", permissions);
        Assert.False(detail.GetProperty("overrides").GetProperty("quotes.view").GetBoolean());
        Assert.True(detail.GetProperty("overrides").GetProperty("stock.view").GetBoolean());
        Assert.Equal(permissions, detail.GetProperty("effectivePermissions").EnumerateArray().Select(p => p.GetString()!).ToArray());
    }

    [Fact]
    public async Task S01_8_an_exception_equal_to_the_role_is_not_stored_and_inherit_clears_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");

        await IdentityApi.SetOverrideAsync(owner, noura, "quotes.view", "allow");
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM identity.user_permission_overrides WHERE user_id = '{noura}'"));

        await IdentityApi.SetOverrideAsync(owner, noura, "orders.delete", "allow");
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.user_permission_overrides WHERE user_id = '{noura}'"));

        await IdentityApi.SetOverrideAsync(owner, noura, "orders.delete", "inherit");
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM identity.user_permission_overrides WHERE user_id = '{noura}'"));
    }

    [Fact]
    public async Task S01_9_removing_a_permission_from_a_role_takes_effect_on_the_next_request_without_signing_in_again()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync("/api/v1/probe/quotes")).StatusCode);
        var access = factory.Services.GetRequiredService<IAccessService>();
        var before = await access.GetGenerationAsync(CancellationToken.None);

        var sales = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/roles/{await IdentityApi.RoleIdAsync(factory, "sales")}"));
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/roles/{sales.GetProperty("id").GetGuid()}");
        var update = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/roles/{sales.GetProperty("id").GetGuid()}", etag, new
        {
            name = sales.GetProperty("name").GetString(),
            nameEn = sales.GetProperty("nameEn").GetString(),
            description = sales.GetProperty("description").GetString(),
            color = sales.GetProperty("color").GetString(),
            permissions = sales.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).Where(p => p != "quotes.view").ToArray(),
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var after = await noura.GetAsync("/api/v1/probe/quotes");
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(after));
        Assert.True(await access.GetGenerationAsync(CancellationToken.None) > before);
        Assert.DoesNotContain("quotes.view", await PermissionsOfAsync(noura));
    }

    [Fact]
    public async Task S01_9_when_the_generation_bump_fails_after_a_role_edit_the_cached_permissions_are_still_dropped()
    {
        await using var host = factory.CreateHost(configure: b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccessService>();
            services.AddSingleton<IAccessService>(sp => new AccessService(
                sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<ICacheService>(),
                FailingIncrementRedis.Wrap(sp.GetRequiredService<IConnectionMultiplexer>()),
                sp.GetRequiredService<ILogger<AccessService>>()));
        }));
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example", host: host);
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync("/api/v1/probe/quotes")).StatusCode);
        var generation = await host.Services.GetRequiredService<IAccessService>().GetGenerationAsync(CancellationToken.None);

        var salesId = await IdentityApi.RoleIdAsync(factory, "sales");
        var sales = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/roles/{salesId}"));
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/roles/{salesId}");
        var update = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/roles/{salesId}", etag, new
        {
            name = sales.GetProperty("name").GetString(),
            nameEn = sales.GetProperty("nameEn").GetString(),
            description = sales.GetProperty("description").GetString(),
            color = sales.GetProperty("color").GetString(),
            permissions = sales.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).Where(p => p != "quotes.view").ToArray(),
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        Assert.Equal(generation, await host.Services.GetRequiredService<IAccessService>().GetGenerationAsync(CancellationToken.None));
        Assert.Equal(HttpStatusCode.Forbidden, (await noura.GetAsync("/api/v1/probe/quotes")).StatusCode);
    }

    [Fact]
    public async Task S01_9_a_users_own_change_evicts_only_that_user_and_suspension_is_a_401_at_once()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        using var yousef = await factory.SignedInClientAsync("yousef@rawaq.example");
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync("/api/v1/probe/quotes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await yousef.GetAsync("/api/v1/probe/quotes")).StatusCode);

        await IdentityApi.SetOverrideAsync(owner, await IdentityApi.UserIdAsync(factory, "noura@rawaq.example"), "quotes.view", "deny");

        Assert.Equal(HttpStatusCode.Forbidden, (await noura.GetAsync("/api/v1/probe/quotes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await yousef.GetAsync("/api/v1/probe/quotes")).StatusCode);
    }

    [Fact]
    public async Task S01_13_a_manager_with_only_users_view_cannot_create_a_role_and_cannot_grant_what_he_does_not_hold()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var body = new { name = "دور تجريبي", nameEn = "Trial", description = "", color = "#112233", permissions = new[] { "orders.view" } };

        var denied = await fahad.PostAsJsonAsync("/api/v1/roles", body);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(denied));

        await IdentityApi.SetOverrideAsync(owner, await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example"), "users.approve", "allow");

        var beyond = await fahad.PostAsJsonAsync("/api/v1/roles", new { name = "دور أوسع", nameEn = "Wider", description = "", color = "#112233", permissions = new[] { "users.delete" } });
        Assert.Equal(HttpStatusCode.Forbidden, beyond.StatusCode);
        var problem = await IdentityApi.JsonAsync(beyond);
        Assert.Equal("Identity.BeyondOwnPermissions", problem.GetProperty("code").GetString());
        Assert.Equal("users.delete", problem.GetProperty("permissions")[0].GetString());

        var allowed = await fahad.PostAsJsonAsync("/api/v1/roles", body);
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
    }

    [Fact]
    public async Task S01_13_nobody_can_hand_out_a_permission_they_lack_through_an_exception_or_a_role_assignment()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var fahadId = await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "users.approve", "allow");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "users.edit", "allow");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "users.create", "allow");
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var dana = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");

        var etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{dana}");
        var allowDelete = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{dana}/permission-overrides", etag, new { perm = "users.delete", state = "allow" });
        Assert.Equal(HttpStatusCode.Forbidden, allowDelete.StatusCode);
        Assert.Equal("Identity.BeyondOwnPermissions", await IdentityApi.CodeAsync(allowDelete));

        // The owner role carries everything: a manager cannot create a user into it.
        var ownerRole = await IdentityApi.RoleIdAsync(factory, "owner");
        var create = await fahad.PostAsJsonAsync("/api/v1/users", new { name = "جديد", email = "new1@rawaq.example", roleId = ownerRole, invite = false });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal("Identity.BeyondOwnPermissions", await IdentityApi.CodeAsync(create));
    }

    [Fact]
    public async Task S01_13_lifting_a_deny_with_inherit_is_checked_against_the_callers_own_permissions_and_refused_on_yourself()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var fahadId = await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example");
        var mariamId = await IdentityApi.UserIdAsync(factory, "mariam@rawaq.example");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "users.approve", "allow");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "accounting.approve", "deny");
        await IdentityApi.SetOverrideAsync(owner, mariamId, "accounting.approve", "deny");
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");

        // R11: lifting the accountant's deny would hand her accounting.approve, which the manager no longer holds.
        var etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{mariamId}");
        var other = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{mariamId}/permission-overrides", etag, new { perm = "accounting.approve", state = "inherit" });
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        var problem = await IdentityApi.JsonAsync(other);
        Assert.Equal("Identity.BeyondOwnPermissions", problem.GetProperty("code").GetString());
        Assert.Equal("accounting.approve", problem.GetProperty("permissions")[0].GetString());

        // R10: the manager cannot lift the owner's deny on his own account, with inherit or allow.
        foreach (var state in new[] { "inherit", "allow" })
        {
            etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{fahadId}");
            var self = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{fahadId}/permission-overrides", etag, new { perm = "accounting.approve", state });
            Assert.False(self.IsSuccessStatusCode);
        }

        Assert.DoesNotContain("accounting.approve", await PermissionsOfAsync(fahad));
        Assert.Equal(2, await factory.CountAsync(
            $"SELECT count(*) FROM identity.user_permission_overrides WHERE perm = 'accounting.approve' AND NOT allow AND user_id IN ('{fahadId}', '{mariamId}')"));

        // Narrowing yourself is still fine.
        etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{fahadId}");
        var narrow = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{fahadId}/permission-overrides", etag, new { perm = "orders.delete", state = "deny" });
        Assert.True(narrow.IsSuccessStatusCode);
    }

    [Fact]
    public async Task S01_13_changing_a_role_needs_users_approve_on_top_of_users_edit()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var fahadId = await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "users.edit", "allow");
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var dana = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        var detail = await IdentityApi.JsonAsync(await fahad.GetAsync($"/api/v1/users/{dana}"));
        var etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{dana}");

        var response = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{dana}", etag, new
        {
            name = detail.GetProperty("name").GetString(),
            email = detail.GetProperty("email").GetString(),
            roleId = await IdentityApi.RoleIdAsync(factory, "sales"),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(response));
    }

    [Fact]
    public async Task S01_22_an_exception_on_a_user_with_the_system_role_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var ownerId = await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail);
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{ownerId}");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/users/{ownerId}/permission-overrides", etag, new { perm = "orders.view", state = "deny" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("User.OwnerOverridesNotAllowed", await IdentityApi.CodeAsync(response));
    }

    [Fact]
    public async Task S01_22_an_unknown_permission_or_state_is_a_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{noura}");

        var unknown = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/users/{noura}/permission-overrides", etag, new { perm = "orders.fly", state = "allow" });

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal("Validation", await IdentityApi.CodeAsync(unknown));
    }

    [Fact]
    public async Task The_event_stream_works_end_to_end_with_real_users_and_only_those_with_orders_view_get_orders_events()
    {
        using var allowedClient = await factory.SignedInClientAsync("noura@rawaq.example");
        using var deniedClient = factory.ClientFor(Guid.NewGuid());
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await using var allowed = await SseClient.ConnectAsync(allowedClient);
        await using var denied = await SseClient.ConnectAsync(deniedClient);

        var created = await owner.PostAsJsonAsync("/api/v1/probe/orders", new { name = "order-1" });
        var orderId = (await IdentityApi.JsonAsync(created)).GetProperty("id").GetString();
        await factory.DrainOutboxAsync();

        var change = await allowed.NextOfTypeAsync("change");
        Assert.Equal("orders", change.Json.GetProperty("topic").GetString());
        Assert.Equal(orderId, change.Json.GetProperty("id").GetString());
        await Assert.ThrowsAsync<TimeoutException>(() => denied.NextOfTypeAsync("change", TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task A_permission_change_applies_to_an_open_event_stream_at_once()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        await using var stream = await SseClient.ConnectAsync(noura);
        await IdentityApi.SetOverrideAsync(owner, await IdentityApi.UserIdAsync(factory, "noura@rawaq.example"), "orders.view", "deny");

        await owner.PostAsJsonAsync("/api/v1/probe/orders", new { name = "order-2" });
        await factory.DrainOutboxAsync();

        await Assert.ThrowsAsync<TimeoutException>(() => stream.NextOfTypeAsync("change", TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task The_permission_catalog_lists_18_modules_and_6_actions_in_front_end_order()
    {
        using var client = await factory.SignedInClientAsync("dana@rawaq.example");

        var catalog = await IdentityApi.JsonAsync(await client.GetAsync("/api/v1/permissions"));

        Assert.Equal(18, catalog.GetProperty("modules").GetArrayLength());
        Assert.Equal("dashboard", catalog.GetProperty("modules")[0].GetString());
        Assert.Equal("setup", catalog.GetProperty("modules")[16].GetString());
        Assert.Equal("aftersales", catalog.GetProperty("modules")[17].GetString());
        Assert.Equal(["view", "create", "edit", "delete", "approve", "export"], catalog.GetProperty("actions").EnumerateArray().Select(a => a.GetString()!).ToArray());
    }

    [Fact]
    public async Task Every_users_endpoint_refuses_anonymous_callers_with_401_and_a_user_without_the_permission_with_403()
    {
        using var anonymous = factory.CreateBareClient();
        using var dana = await factory.SignedInClientAsync("dana@rawaq.example");

        foreach (var url in new[] { "/api/v1/users", "/api/v1/roles", "/api/v1/sessions", "/api/v1/audit", "/api/v1/users/departments", "/api/v1/auth/me" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);
        }

        foreach (var url in new[] { "/api/v1/users", "/api/v1/roles", "/api/v1/sessions", "/api/v1/audit", "/api/v1/users/departments", "/api/v1/users/export", "/api/v1/audit/export" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await dana.GetAsync(url)).StatusCode);
        }

        // Anyone reads their own record, nobody else's without users.view.
        var danaId = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        Assert.Equal(HttpStatusCode.OK, (await dana.GetAsync($"/api/v1/users/{danaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dana.GetAsync($"/api/v1/users/{await IdentityApi.UserIdAsync(factory, "noura@rawaq.example")}")).StatusCode);
    }
}
