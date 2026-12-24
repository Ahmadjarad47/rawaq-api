using System.Net;
using System.Text.Json;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Tracking;

/// <summary>S27.17 and S27.19: the permissions of the office endpoints and the tracking settings.</summary>
[Collection(ApiCollection.Name)]
public sealed class TrackingAdminTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => TrackingApi.ResetAsync(factory);

    public Task DisposeAsync() => TrackingApi.ResetAsync(factory);

    [Fact]
    public async Task S27_17_reading_needs_orders_view_and_sending_revoking_or_regenerating_need_orders_edit()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateSimpleAsync(owner, products);
        var id = OrdersApi.IdOf(order);
        using var anonymous = factory.CreateBareClient();
        using var nobody = AftersalesApi.ClientWith(factory, "dashboard.view");
        using var viewer = AftersalesApi.ClientWith(factory, "orders.view");

        Assert.Equal(HttpStatusCode.Unauthorized, (await TrackingApi.StateAsync(anonymous, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await TrackingApi.StateAsync(nobody, id)).StatusCode);
        var state = await TrackingApi.StateOkAsync(viewer, id);
        Assert.True(state.GetProperty("active").GetBoolean());
        Assert.EndsWith("/track/" + await TrackingApi.TokenOfAsync(factory, id), state.GetProperty("url").GetString(), StringComparison.Ordinal);
        Assert.Equal("tracking-link", state.GetProperty("messages")[0].GetProperty("templateCode").GetString());

        Assert.Equal(HttpStatusCode.Forbidden, (await TrackingApi.SendAsync(viewer, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await TrackingApi.ActionAsync(viewer, id, "revoke", OrdersApi.Etag(order))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await TrackingApi.ActionAsync(viewer, id, "regenerate", OrdersApi.Etag(order))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await TrackingApi.SendAsync(anonymous, id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await TrackingApi.StateAsync(owner, Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task S27_19_the_tracking_settings_are_saved_with_setup_edit_and_if_match()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var settings = await IdentityApi.JsonAsync(await owner.GetAsync("/api/v1/settings"));
        var etag = $"\"{settings.GetProperty("version").GetUInt32()}\"";
        var body = new { msgCreated = false, msgReady = true, msgScheduled = false, msgInstalled = true, showBalance = false, msgQuality = false };
        using var viewer = AftersalesApi.ClientWith(factory, "setup.view");

        Assert.True(settings.GetProperty("tracking").GetProperty("msgCreated").GetBoolean());
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/tracking", null, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await IdentityApi.SendAsync(viewer, HttpMethod.Put, "/api/v1/settings/tracking", etag, body)).StatusCode);

        var saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/tracking", etag, body);
        var tracking = (await IdentityApi.JsonAsync(saved)).GetProperty("tracking");
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.False(tracking.GetProperty("msgCreated").GetBoolean());
        Assert.False(tracking.GetProperty("msgScheduled").GetBoolean());
        Assert.False(tracking.GetProperty("msgQuality").GetBoolean());
        Assert.True(tracking.GetProperty("msgProduction").GetBoolean());
        Assert.False(tracking.GetProperty("showBalance").GetBoolean());
        Assert.Equal("0", await factory.ScalarAsync("SELECT tracking_show_balance::int FROM masterdata.settings"));
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/tracking", etag, body)).StatusCode);
    }
}
