using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>S02.15 and S02.18: public-site projects, their references, hiding by deactivation and the delete race.</summary>
[Collection(ApiCollection.Name)]
public sealed class SiteProjectTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S02_15_a_project_with_a_deactivated_colour_is_422_on_create()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var black = await MasterDataApi.LookupAsync(owner, "door-color", "black");
        await MasterDataApi.UpdateLookupAsync(owner, black, ("active", false));

        var response = await owner.PostAsJsonAsync("/api/v1/site-projects", MasterDataApi.SiteProjectBody(color: "black"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("SiteProject.InactiveReference", await IdentityApi.CodeAsync(response));
    }

    [Fact]
    public async Task S02_15_unknown_references_are_422_and_bad_fields_are_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var unknown = await owner.PostAsJsonAsync("/api/v1/site-projects", MasterDataApi.SiteProjectBody(sector: "mars"));
        var noName = await owner.PostAsJsonAsync("/api/v1/site-projects", MasterDataApi.SiteProjectBody(nameEn: " "));
        var year = await owner.PostAsJsonAsync("/api/v1/site-projects", new { sector = "villas", nameAr = "x", nameEn = "x", cityAr = "x", cityEn = "x", doors = 1, year = 1999, family = "plain", color = "white", active = true, order = 1 });
        var doors = await owner.PostAsJsonAsync("/api/v1/site-projects", new { sector = "villas", nameAr = "x", nameEn = "x", cityAr = "x", cityEn = "x", doors = 0, year = 2026, family = "plain", color = "white", active = true, order = 1 });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("SiteProject.UnknownReference", await IdentityApi.CodeAsync(unknown));
        Assert.Equal("SiteProject.NameRequired", await IdentityApi.CodeAsync(noName));
        Assert.Equal("SiteProject.YearInvalid", await IdentityApi.CodeAsync(year));
        Assert.Equal("SiteProject.DoorsInvalid", await IdentityApi.CodeAsync(doors));
        Assert.Equal(6, await factory.CountAsync("SELECT count(*) FROM masterdata.site_projects"));
    }

    [Fact]
    public async Task S02_15_deactivating_a_project_hides_it_from_the_bundle_but_not_from_the_admin_list()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var all = await owner.GetFromJsonAsync<JsonElement>("/api/v1/site-projects");
        var first = all[0];
        Assert.Equal(6, all.GetArrayLength());

        var body = new
        {
            sector = first.GetProperty("sector").GetString(),
            nameAr = first.GetProperty("nameAr").GetString(),
            nameEn = first.GetProperty("nameEn").GetString(),
            cityAr = first.GetProperty("cityAr").GetString(),
            cityEn = first.GetProperty("cityEn").GetString(),
            doors = first.GetProperty("doors").GetInt32(),
            year = first.GetProperty("year").GetInt32(),
            family = first.GetProperty("family").GetString(),
            color = first.GetProperty("color").GetString(),
            active = false,
            order = first.GetProperty("order").GetInt32(),
        };
        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/site-projects/{first.GetProperty("id").GetGuid()}", $"\"{first.GetProperty("version").GetUInt32()}\"", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(5, (await MasterDataApi.BundleAsync(anonymous)).GetProperty("projects").GetArrayLength());
        Assert.Equal(6, (await owner.GetFromJsonAsync<JsonElement>("/api/v1/site-projects")).GetArrayLength());
        Assert.Equal(5, (await owner.GetFromJsonAsync<JsonElement>("/api/v1/site-projects?active=true")).GetArrayLength());
        Assert.Equal(1, (await owner.GetFromJsonAsync<JsonElement>("/api/v1/site-projects?active=false")).GetArrayLength());
    }

    [Fact]
    public async Task An_existing_project_keeps_a_colour_that_was_switched_off_later_but_cannot_move_to_another_inactive_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var projects = await owner.GetFromJsonAsync<JsonElement>("/api/v1/site-projects");
        var project = projects.EnumerateArray().First(p => p.GetProperty("color").GetString() == "walnut");
        var walnut = await MasterDataApi.LookupAsync(owner, "door-color", "walnut");
        var black = await MasterDataApi.LookupAsync(owner, "door-color", "black");
        await MasterDataApi.UpdateLookupAsync(owner, walnut, ("active", false));
        await MasterDataApi.UpdateLookupAsync(owner, black, ("active", false));
        var url = $"/api/v1/site-projects/{project.GetProperty("id").GetGuid()}";
        object Body(string color, string nameEn) => new
        {
            sector = "villas", nameAr = "فيلا", nameEn, cityAr = "القرين", cityEn = "Al-Qurain", doors = 24, year = 2026, family = "luxury", color, active = true, order = 1,
        };

        var keep = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, $"\"{project.GetProperty("version").GetUInt32()}\"", Body("walnut", "Renamed"));
        var move = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, keep.Headers.ETag!.ToString(), Body("black", "Renamed"));

        Assert.Equal(HttpStatusCode.OK, keep.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, move.StatusCode);
        Assert.Equal("SiteProject.InactiveReference", await IdentityApi.CodeAsync(move));
    }

    [Fact]
    public async Task A_project_is_created_deleted_and_audited_and_a_viewer_cannot_write()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");

        var denied = await viewer.PostAsJsonAsync("/api/v1/site-projects", MasterDataApi.SiteProjectBody());
        var created = await owner.PostAsJsonAsync("/api/v1/site-projects", MasterDataApi.SiteProjectBody());
        var project = await created.Content.ReadFromJsonAsync<JsonElement>();
        var url = $"/api/v1/site-projects/{project.GetProperty("id").GetGuid()}";
        var deniedDelete = await IdentityApi.SendAsync(viewer, HttpMethod.Delete, url, created.Headers.ETag!.ToString());
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, "\"1\"");
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, created.Headers.ETag!.ToString());

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(6, await factory.CountAsync("SELECT count(*) FROM masterdata.site_projects"));
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE category = 'data' AND entity = 'masterdata.site_projects'"));
    }

    [Fact]
    public async Task S02_18_deleting_a_colour_while_a_project_is_added_with_it_lets_only_one_win_and_never_leaves_a_project_without_its_colour()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        for (var round = 0; round < 8; round++)
        {
            var code = $"race-{round}";
            var made = await MasterDataApi.CreateLookupAsync(owner, "door-color", $"لون {round}", new { hex = "#abcdef" }, code: code);
            var color = await made.Content.ReadFromJsonAsync<JsonElement>();

            var delete = MasterDataApi.DeleteLookupAsync(owner, color);
            var add = owner.PostAsJsonAsync("/api/v1/site-projects", MasterDataApi.SiteProjectBody(color: code, nameEn: $"Race {round}"));
            var results = await Task.WhenAll(delete, add);

            var deleted = results[0].StatusCode == HttpStatusCode.NoContent;
            var created = results[1].StatusCode == HttpStatusCode.Created;
            Assert.True(deleted ^ created, $"round {round}: delete {results[0].StatusCode}, add {results[1].StatusCode}");
            var loser = deleted ? results[1] : results[0];
            Assert.Contains(await IdentityApi.CodeAsync(loser), new[] { "Lookup.InUse", "Conflict.Reference", "SiteProject.UnknownReference" });

            var colors = await factory.CountAsync($"SELECT count(*) FROM masterdata.lookups WHERE kind = 'door-color' AND code = '{code}'");
            var projects = await factory.CountAsync($"SELECT count(*) FROM masterdata.site_projects WHERE color = '{code}'");
            Assert.Equal(deleted ? 0 : 1, colors);
            Assert.Equal(created ? 1 : 0, projects);
        }
    }
}
