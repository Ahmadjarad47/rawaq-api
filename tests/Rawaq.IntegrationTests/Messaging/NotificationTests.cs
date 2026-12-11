using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>S18.1 to S18.5 and S18.19: the internal notifications, who sees them, the live push and the cleanup.</summary>
[Collection(ApiCollection.Name)]
public sealed class NotificationTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMessagingAsync();

    public Task DisposeAsync() => factory.ResetMessagingAsync();

    [Fact]
    public async Task S18_1_the_same_dedupe_key_gives_one_row_and_one_event_in_one_or_two_transactions()
    {
        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("quotes.view", "k1"), MessagingApi.Draft("quotes.view", "k1"));
        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("quotes.view", "k1"));

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE type = 'notification'"));
    }

    [Fact]
    public async Task S18_2_a_notification_for_a_permission_is_seen_by_its_holders_only_and_others_get_404_on_read()
    {
        var holder = Guid.NewGuid();
        var other = Guid.NewGuid();
        factory.Permissions.Grant(holder, "quotes.view");
        using var holderClient = factory.ClientFor(holder);
        using var otherClient = factory.ClientFor(other);
        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("quotes.view"));

        var seen = await MessagingApi.ListAsync(holderClient);
        var notSeen = await MessagingApi.ListAsync(otherClient);
        var id = seen.GetProperty("items")[0].GetProperty("id").GetString();

        Assert.Equal(1, seen.GetProperty("total").GetInt32());
        Assert.Equal("warn", seen.GetProperty("items")[0].GetProperty("severity").GetString());
        Assert.Equal("Title", seen.GetProperty("items")[0].GetProperty("title").GetProperty("en").GetString());
        Assert.False(seen.GetProperty("items")[0].GetProperty("read").GetBoolean());
        Assert.Equal(1, await MessagingApi.UnreadAsync(holderClient));
        Assert.Equal(0, notSeen.GetProperty("total").GetInt32());
        Assert.Equal(0, await MessagingApi.UnreadAsync(otherClient));
        var denied = await otherClient.PostAsync($"{MessagingApi.Notifications}/{id}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Equal("Notification.NotFound", await IdentityApi.CodeAsync(denied));
        var ok = await holderClient.PostAsync($"{MessagingApi.Notifications}/{id}/read", null);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal(0, await MessagingApi.UnreadAsync(holderClient));
    }

    [Fact]
    public async Task S18_3_withdrawing_the_permission_hides_the_notification_at_once()
    {
        var user = Guid.NewGuid();
        factory.Permissions.Grant(user, "quotes.view");
        using var client = factory.ClientFor(user);
        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("quotes.view"));
        Assert.Equal(1, (await MessagingApi.ListAsync(client)).GetProperty("total").GetInt32());

        await MessagingApi.RevokeAllAsync(factory, user);

        Assert.Equal(0, (await MessagingApi.ListAsync(client)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S18_4_read_all_zeroes_the_counter_and_a_new_notification_makes_it_one()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("dashboard.view", "a"), MessagingApi.Draft("orders.view", "b"));
        Assert.Equal(2, await MessagingApi.UnreadAsync(owner));

        var response = await owner.PostAsync($"{MessagingApi.Notifications}/read-all", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await MessagingApi.UnreadAsync(owner));
        Assert.Equal(0, (await MessagingApi.ListAsync(owner, "unread=true")).GetProperty("total").GetInt32());

        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("dashboard.view", "c"));
        Assert.Equal(1, await MessagingApi.UnreadAsync(owner));
        Assert.Equal(3, (await MessagingApi.ListAsync(owner)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S18_5_the_push_reaches_the_holders_of_the_permission_and_a_targeted_one_only_its_user()
    {
        var holder = Guid.NewGuid();
        var other = Guid.NewGuid();
        factory.Permissions.Grant(holder, "quotes.view");
        using var holderClient = factory.ClientFor(holder);
        using var otherClient = factory.ClientFor(other);
        await using var a = await SseClient.ConnectAsync(holderClient);
        await using var b = await SseClient.ConnectAsync(otherClient);

        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("quotes.view"));
        await factory.DrainOutboxAsync();

        var pushed = await a.NextOfTypeAsync("notification");
        Assert.Equal("notifications", pushed.Json.GetProperty("topic").GetString());
        Assert.Equal("created", pushed.Json.GetProperty("action").GetString());
        Assert.Equal("Title", pushed.Json.GetProperty("data").GetProperty("title").GetProperty("en").GetString());
        Assert.Equal("/admin/orders", pushed.Json.GetProperty("data").GetProperty("link").GetString());

        await MessagingApi.NotifyAsync(factory.Services, new Rawaq.Application.Abstractions.Notifications.NotificationDraft(
            "personal", Rawaq.Application.Abstractions.Notifications.NotificationSeverity.Info, new("t", "t"), new("b", "b"), null, null, other));
        await factory.DrainOutboxAsync();

        // The first notification b receives is the targeted one: the permission one never reached it.
        var targeted = await b.NextOfTypeAsync("notification");
        Assert.Equal("personal", targeted.Json.GetProperty("data").GetProperty("kind").GetString());
        await Assert.ThrowsAsync<TimeoutException>(() => a.NextOfTypeAsync("notification", TimeSpan.FromMilliseconds(800)));
        Assert.Equal(1, (await MessagingApi.ListAsync(otherClient)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S18_19_cleanup_deletes_an_expired_notification_with_its_read_marks()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        await MessagingApi.NotifyAsync(factory.Services, MessagingApi.Draft("dashboard.view", "old"), MessagingApi.Draft("dashboard.view", "fresh"));
        await owner.PostAsync($"{MessagingApi.Notifications}/read-all", null);
        await factory.ExecuteAsync("UPDATE messaging.notifications SET expires_at = now() - interval '1 day' WHERE dedupe_key = 'old'");

        var run = await owner.PostAsync("/api/v1/daily-tasks/notifications-cleanup/run", null);

        Assert.Equal(HttpStatusCode.OK, run.StatusCode);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notification_reads"));
    }
}
