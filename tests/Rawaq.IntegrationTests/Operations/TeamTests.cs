using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>Spec 08 R13 and S8.19 (teams): the team endpoints, the members, the delete guard with the usage list, and the permissions.</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamTests(ApiFactory factory) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await factory.ResetOrdersAsync();
        await factory.ReseedOperationsAsync();
    }

    public async Task DisposeAsync()
    {
        await factory.ResetOrdersAsync();
        await factory.ReseedOperationsAsync();
    }

    private static object BodyOf(JsonElement team, string[]? members = null, string? kind = null, bool? active = null) => new
    {
        name = team.GetProperty("name").GetString(),
        nameEn = team.GetProperty("nameEn").GetString(),
        kind = kind ?? team.GetProperty("kind").GetString(),
        members = members ?? [.. team.GetProperty("members").EnumerateArray().Select(m => m.GetString()!)],
        active = active ?? team.GetProperty("active").GetBoolean(),
    };

    [Fact]
    public async Task A_team_is_created_read_edited_and_deleted_with_its_members_in_order()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var created = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody("فريق ج", "installation", ["سالم", "فهد", "بدر"]));
        var team = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = OperationsApi.IdOf(team);
        var read = await owner.GetAsync($"{OperationsApi.Teams}/{id}");
        var edited = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Teams}/{id}", OperationsApi.Etag(team), BodyOf(team, ["فهد", "سالم"]));
        var afterEdit = await edited.Content.ReadFromJsonAsync<JsonElement>();
        var listed = (await OperationsApi.GetAsync(owner, $"{OperationsApi.Teams}?kind=installation")).EnumerateArray().Single(t => OperationsApi.IdOf(t) == id);
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Teams}/{id}", OperationsApi.Etag(team), BodyOf(team, ["x"]));
        var noHeader = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Teams}/{id}", null, BodyOf(team, ["x"]));
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Teams}/{id}", OperationsApi.Etag(afterEdit));
        var gone = await owner.GetAsync($"{OperationsApi.Teams}/{id}");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(["سالم", "فهد", "بدر"], team.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(OperationsApi.Etag(team), created.Headers.ETag!.ToString());
        Assert.Equal($"/api/v1/teams/{id}", created.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(["فهد", "سالم"], afterEdit.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.NotEqual(OperationsApi.Etag(team), OperationsApi.Etag(afterEdit));
        Assert.Equal(["فهد", "سالم"], listed.GetProperty("members").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noHeader.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM operations.team_members WHERE team_id = '{id}'"));
    }

    [Fact]
    public async Task R13_a_team_needs_at_least_one_member_and_valid_names_and_kind()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var none = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(members: []));
        var blank = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(members: [" "]));
        var oneBlank = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(members: ["خالد", ""]));
        var missing = await owner.PostAsJsonAsync(OperationsApi.Teams, new { name = "x", kind = "delivery" });
        var noName = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(name: ""));
        var badKind = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(kind: "cleaning"));

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal("Team.NoMembers", await OperationsApi.CodeOf(none));
        Assert.Equal("Team.NoMembers", await OperationsApi.CodeOf(blank));
        Assert.Equal("Team.MemberInvalid", await OperationsApi.CodeOf(oneBlank));
        Assert.Equal("Team.NoMembers", await OperationsApi.CodeOf(missing));
        Assert.Equal("Team.NameInvalid", await OperationsApi.CodeOf(noName));
        Assert.Equal(HttpStatusCode.BadRequest, badKind.StatusCode);
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.teams"));
    }

    [Fact]
    public async Task The_list_filters_by_kind_and_by_active()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var stopped = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody("معطل", "delivery", active: false));
        Assert.Equal(HttpStatusCode.Created, stopped.StatusCode);

        var all = await OperationsApi.GetAsync(owner, OperationsApi.Teams);
        var delivery = await OperationsApi.GetAsync(owner, $"{OperationsApi.Teams}?kind=delivery");
        var active = await OperationsApi.GetAsync(owner, $"{OperationsApi.Teams}?active=true");
        var inactive = await OperationsApi.GetAsync(owner, $"{OperationsApi.Teams}?kind=delivery&active=false");
        var bad = await owner.GetAsync($"{OperationsApi.Teams}?kind=cleaning");

        Assert.Equal(5, all.GetArrayLength());
        Assert.Equal(3, delivery.GetArrayLength());
        Assert.Equal(4, active.GetArrayLength());
        Assert.Equal("معطل", Assert.Single(inactive.EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task S8_19_a_team_with_jobs_cannot_be_deleted_and_the_usage_lists_the_jobs()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var team = (await OperationsApi.GetAsync(owner, $"{OperationsApi.Teams}?kind=delivery")).EnumerateArray().First(t => t.GetProperty("nameEn").GetString() == "Delivery team A");
        var jobs = await factory.CountAsync($"SELECT count(*) FROM operations.jobs WHERE team_id = '{OperationsApi.IdOf(team)}'");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Teams}/{OperationsApi.IdOf(team)}", OperationsApi.Etag(team));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(jobs > 0);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Team.InUse", problem.GetProperty("code").GetString());
        var usage = Assert.Single(problem.GetProperty("usage").EnumerateArray());
        Assert.Equal("jobs", usage.GetProperty("source").GetString());
        Assert.Equal(jobs, usage.GetProperty("n").GetInt32());
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.teams"));
    }

    [Fact]
    public async Task A_team_with_jobs_can_be_stopped_but_cannot_change_kind()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var team = (await OperationsApi.GetAsync(owner, $"{OperationsApi.Teams}?kind=delivery")).EnumerateArray().First(t => t.GetProperty("nameEn").GetString() == "Delivery team A");
        var url = $"{OperationsApi.Teams}/{OperationsApi.IdOf(team)}";

        var kind = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(team), BodyOf(team, kind: "installation"));
        var stop = await IdentityApi.SendAsync(owner, HttpMethod.Put, url, OperationsApi.Etag(team), BodyOf(team, active: false));

        Assert.Equal(HttpStatusCode.Conflict, kind.StatusCode);
        Assert.Equal("Team.KindLocked", await OperationsApi.CodeOf(kind));
        Assert.Equal(HttpStatusCode.OK, stop.StatusCode);
        Assert.False((await stop.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task A_team_with_no_jobs_is_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var created = await OperationsApi.GetAsync(owner, OperationsApi.Teams);
        var team = await (await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody())).Content.ReadFromJsonAsync<JsonElement>();

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Teams}/{OperationsApi.IdOf(team)}", OperationsApi.Etag(team));

        Assert.Equal(created.GetArrayLength(), (await OperationsApi.GetAsync(owner, OperationsApi.Teams)).GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task The_team_endpoints_need_the_delivery_permissions()
    {
        var viewer = Guid.CreateVersion7();
        var creator = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "delivery.view");
        factory.Permissions.Grant(creator, "delivery.view");
        factory.Permissions.Grant(creator, "delivery.create");
        using var viewerClient = factory.ClientFor(viewer);
        using var creatorClient = factory.ClientFor(creator);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var team = (await OperationsApi.GetAsync(owner, OperationsApi.Teams))[0];

        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync(OperationsApi.Teams)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await creatorClient.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody("جديد"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(creatorClient, HttpMethod.Put, $"{OperationsApi.Teams}/{OperationsApi.IdOf(team)}", OperationsApi.Etag(team), BodyOf(team))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(creatorClient, HttpMethod.Delete, $"{OperationsApi.Teams}/{OperationsApi.IdOf(team)}", OperationsApi.Etag(team))).StatusCode);
    }
}
