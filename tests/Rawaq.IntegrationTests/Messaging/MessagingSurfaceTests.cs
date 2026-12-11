using System.Net;
using System.Net.Http.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>S18.21: nobody signed in gets 401 on every route, and the permissions of the screens are enforced.</summary>
[Collection(ApiCollection.Name)]
public sealed class MessagingSurfaceTests(ApiFactory factory)
{
    private static readonly (HttpMethod Method, string Url)[] Routes =
    [
        (HttpMethod.Get, "/api/v1/notifications"),
        (HttpMethod.Get, "/api/v1/notifications/unread-count"),
        (HttpMethod.Post, "/api/v1/notifications/read-all"),
        (HttpMethod.Post, "/api/v1/notifications/00000000-0000-0000-0000-000000000001/read"),
        (HttpMethod.Get, "/api/v1/messages"),
        (HttpMethod.Get, "/api/v1/messages/00000000-0000-0000-0000-000000000001"),
        (HttpMethod.Post, "/api/v1/messages"),
        (HttpMethod.Post, "/api/v1/messages/00000000-0000-0000-0000-000000000001/sent"),
        (HttpMethod.Post, "/api/v1/messages/00000000-0000-0000-0000-000000000001/cancel"),
        (HttpMethod.Post, "/api/v1/messages/00000000-0000-0000-0000-000000000001/retry"),
        (HttpMethod.Get, "/api/v1/message-templates"),
        (HttpMethod.Put, "/api/v1/message-templates/general"),
        (HttpMethod.Post, "/api/v1/message-templates/general/preview"),
        (HttpMethod.Get, "/api/v1/daily-tasks"),
        (HttpMethod.Post, "/api/v1/daily-tasks/digest/run"),
        (HttpMethod.Get, "/api/v1/insights/digest"),
        (HttpMethod.Put, "/api/v1/settings/messaging"),
    ];

    [Fact]
    public async Task S18_21_every_route_answers_401_without_a_sign_in()
    {
        using var anonymous = factory.CreateBareClient();
        foreach (var (method, url) in Routes)
        {
            var response = await anonymous.SendAsync(new HttpRequestMessage(method, url));
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {url} answered {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task S18_21_the_screens_need_their_permissions()
    {
        var plain = Guid.NewGuid();
        var viewer = Guid.NewGuid();
        factory.Permissions.Grant(viewer, "customers.view");
        using var plainClient = factory.ClientFor(plain);
        using var viewerClient = factory.ClientFor(viewer);

        Assert.Equal(HttpStatusCode.Forbidden, (await plainClient.GetAsync("/api/v1/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/api/v1/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plainClient.GetAsync("/api/v1/message-templates")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/api/v1/message-templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.PostAsJsonAsync("/api/v1/message-templates/general/preview", new { lang = "ar" })).StatusCode);
        var put = new HttpRequestMessage(HttpMethod.Put, "/api/v1/message-templates/general") { Content = JsonContent.Create(new { bodyAr = "a", bodyEn = "b", active = true }) };
        put.Headers.TryAddWithoutValidation("If-Match", "\"1\"");
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.SendAsync(put)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync("/api/v1/daily-tasks")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.PostAsync("/api/v1/daily-tasks/digest/run", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerClient.GetAsync("/api/v1/insights/digest")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plainClient.PostAsJsonAsync("/api/v1/messages", new { templateCode = "general" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await plainClient.GetAsync("/api/v1/notifications")).StatusCode);
    }
}
