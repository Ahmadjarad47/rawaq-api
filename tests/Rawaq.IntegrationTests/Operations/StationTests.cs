using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>Spec 08 R6 and S8.1, S8.5: the station endpoints, the capacity limits, the concurrency headers and the permissions.</summary>
[Collection(ApiCollection.Name)]
public sealed class StationTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ReseedOperationsAsync();

    public Task DisposeAsync() => factory.ReseedOperationsAsync();

    private static object BodyOf(JsonElement station, bool? active = null, int? doors = null, string? name = null) => new
    {
        name = name ?? station.GetProperty("name").GetString(),
        nameEn = station.GetProperty("nameEn").GetString(),
        kind = station.GetProperty("kind").GetString(),
        doorsPerDay = doors ?? station.GetProperty("doorsPerDay").GetInt32(),
        active = active ?? station.GetProperty("active").GetBoolean(),
    };

    [Fact]
    public async Task S8_1_stopping_the_finishing_station_makes_the_capacity_of_the_load_and_the_queue_14()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var before = (await OperationsApi.GetAsync(owner, "/api/v1/production/load")).GetProperty("capacity").GetInt32();
        var queueBefore = (await OperationsApi.GetAsync(owner, "/api/v1/production/queue")).GetProperty("capacity").GetInt32();
        var finishing = await OperationsApi.StationByKindAsync(owner, "finishing");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Stations}/{OperationsApi.IdOf(finishing)}", OperationsApi.Etag(finishing), BodyOf(finishing, active: false));
        var load = await OperationsApi.GetAsync(owner, "/api/v1/production/load");
        var queue = await OperationsApi.GetAsync(owner, "/api/v1/production/queue");

        Assert.Equal(12, before);
        Assert.Equal(12, queueBefore);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(14, load.GetProperty("capacity").GetInt32());
        Assert.Equal(14, queue.GetProperty("capacity").GetInt32());
        var stopped = load.GetProperty("stations").EnumerateArray().Single(s => s.GetProperty("station").GetProperty("kind").GetString() == "finishing");
        Assert.All(stopped.GetProperty("days").EnumerateArray(), d =>
        {
            Assert.Equal(0, d.GetProperty("capacity").GetInt32());
            Assert.Equal(0m, d.GetProperty("planned").GetDecimal());
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1001)]
    public async Task S8_5_a_capacity_outside_1_to_1000_is_a_400_and_nothing_is_saved(int doors)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody(doors: doors));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Station.InvalidCapacity", await OperationsApi.CodeOf(response));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.stations"));
    }

    [Fact]
    public async Task A_station_needs_a_name_a_kind_and_a_capacity_and_an_unknown_kind_is_a_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var noName = await owner.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody(name: " "));
        var noKind = await owner.PostAsJsonAsync(OperationsApi.Stations, new { name = "x", doorsPerDay = 5, active = true });
        var noCapacity = await owner.PostAsJsonAsync(OperationsApi.Stations, new { name = "x", kind = "cutting", active = true });
        var unknownKind = await owner.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody(kind: "welding"));
        var longName = await owner.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody(name: new string('س', 81)));

        Assert.Equal("Station.NameInvalid", await OperationsApi.CodeOf(noName));
        Assert.Equal("Station.KindInvalid", await OperationsApi.CodeOf(noKind));
        Assert.Equal("Station.InvalidCapacity", await OperationsApi.CodeOf(noCapacity));
        Assert.Equal(HttpStatusCode.BadRequest, unknownKind.StatusCode);
        Assert.Equal("Station.NameInvalid", await OperationsApi.CodeOf(longName));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.stations"));
    }

    [Fact]
    public async Task A_station_is_created_read_edited_and_deleted_with_its_etag()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var created = await owner.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody("الدهان", "finishing", 8));
        var station = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = OperationsApi.IdOf(station);
        var read = await owner.GetAsync($"{OperationsApi.Stations}/{id}");
        var edited = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Stations}/{id}", OperationsApi.Etag(station), BodyOf(station, doors: 9, name: "الدهان والطلاء"));
        var afterEdit = await edited.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Stations}/{id}", OperationsApi.Etag(station), BodyOf(station, doors: 10));
        var noHeader = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Stations}/{id}", null, BodyOf(station, doors: 10));
        var staleDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Stations}/{id}", OperationsApi.Etag(station));
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{OperationsApi.Stations}/{id}", OperationsApi.Etag(afterEdit));
        var gone = await owner.GetAsync($"{OperationsApi.Stations}/{id}");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"/api/v1/stations/{id}", created.Headers.Location!.OriginalString);
        Assert.Equal(5, station.GetProperty("sortOrder").GetInt32());
        Assert.True(station.GetProperty("active").GetBoolean());
        Assert.Equal(OperationsApi.Etag(station), created.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(OperationsApi.Etag(station), read.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(9, afterEdit.GetProperty("doorsPerDay").GetInt32());
        Assert.Equal("الدهان والطلاء", afterEdit.GetProperty("name").GetString());
        Assert.Equal(5, afterEdit.GetProperty("sortOrder").GetInt32());
        Assert.NotEqual(OperationsApi.Etag(station), OperationsApi.Etag(afterEdit));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noHeader.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal("Station.NotFound", await OperationsApi.CodeOf(gone));
        Assert.Equal(4, (await OperationsApi.GetAsync(owner, OperationsApi.Stations)).GetArrayLength());
    }

    [Fact]
    public async Task The_station_list_is_in_display_order_and_an_edit_with_a_new_position_moves_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var cutting = await OperationsApi.StationByKindAsync(owner, "cutting");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{OperationsApi.Stations}/{OperationsApi.IdOf(cutting)}", OperationsApi.Etag(cutting), new
        {
            name = cutting.GetProperty("name").GetString(),
            kind = "cutting",
            doorsPerDay = 18,
            active = true,
            sortOrder = 9,
        });
        var kinds = (await OperationsApi.GetAsync(owner, OperationsApi.Stations)).EnumerateArray().Select(s => s.GetProperty("kind").GetString()).ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["assembly", "finishing", "packing", "cutting"], kinds);
    }

    [Fact]
    public async Task The_station_endpoints_need_the_production_permissions()
    {
        var viewer = Guid.CreateVersion7();
        var editor = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "production.view");
        factory.Permissions.Grant(editor, "production.view");
        factory.Permissions.Grant(editor, "production.create");
        using var viewerClient = factory.ClientFor(viewer);
        using var editorClient = factory.ClientFor(editor);
        using var anonymous = factory.CreateBareClient();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var cutting = await OperationsApi.StationByKindAsync(owner, "cutting");
        var url = $"{OperationsApi.Stations}/{OperationsApi.IdOf(cutting)}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(OperationsApi.Stations)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync(OperationsApi.Stations)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/api/v1/production/load")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await editorClient.PostAsJsonAsync(OperationsApi.Stations, OperationsApi.StationBody("مضافة"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(editorClient, HttpMethod.Put, url, OperationsApi.Etag(cutting), BodyOf(cutting, doors: 20))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(editorClient, HttpMethod.Delete, url, OperationsApi.Etag(cutting))).StatusCode);
    }
}
