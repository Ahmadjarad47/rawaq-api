using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Common;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Messaging;

/// <summary>HTTP and service helpers so the part 18 scenarios read like the spec.</summary>
public static class MessagingApi
{
    public const string Notifications = "/api/v1/notifications";
    public const string Messages = "/api/v1/messages";

    /// <summary>What another part does: notifies inside its own transaction and saves.</summary>
    public static async Task NotifyAsync(IServiceProvider services, params NotificationDraft[] drafts)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notifier = scope.ServiceProvider.GetRequiredService<INotifier>();
        var result = await db.InTransactionAsync(async token =>
        {
            foreach (var draft in drafts)
            {
                await notifier.NotifyAsync(draft, token);
            }

            await db.SaveChangesAsync(token);
            return Result.Success();
        });
        Assert.True(result.IsSuccess);
    }

    public static NotificationDraft Draft(string permission, string? dedupe = null, Guid? userId = null, string kind = "test-kind") =>
        new(kind, NotificationSeverity.Warn, new LocalizedText("عنوان", "Title"), new LocalizedText("نص", "Body"), "/admin/orders", permission, userId, DedupeKey: dedupe);

    /// <summary>What another part does with the messenger: queues inside its own transaction and saves.</summary>
    public static async Task<QueueResult> QueueAsync(IServiceProvider services, CustomerMessageDraft draft)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var messenger = scope.ServiceProvider.GetRequiredService<ICustomerMessenger>();
        QueueResult? queued = null;
        var result = await db.InTransactionAsync(async token =>
        {
            queued = await messenger.QueueAsync(draft, token);
            await db.SaveChangesAsync(token);
            return Result.Success();
        });
        Assert.True(result.IsSuccess);
        return queued!;
    }

    public static CustomerMessageDraft General(string phone = "9912 3456", string text = "طلبك جاهز", string? subjectType = null, Guid? subjectId = null, string? dedupe = null) =>
        new("general", new MessageRecipient("علي", phone), new Dictionary<string, string> { ["text"] = text }, SubjectType: subjectType, SubjectId: subjectId, DedupeKey: dedupe);

    public static async Task<JsonElement> ListAsync(HttpClient client, string query = "") =>
        await IdentityApi.JsonAsync(await client.GetAsync($"{Notifications}{(query.Length == 0 ? string.Empty : "?" + query)}"));

    public static async Task<int> UnreadAsync(HttpClient client) =>
        (await IdentityApi.JsonAsync(await client.GetAsync($"{Notifications}/unread-count"))).GetProperty("count").GetInt32();

    public static Task<HttpResponseMessage> PostMessageAsync(HttpClient client, object body) => client.PostAsJsonAsync(Messages, body);

    public static async Task<Guid> OnlyMessageIdAsync(ApiFactory factory) =>
        Guid.Parse(await factory.ScalarAsync("SELECT id FROM messaging.outbound_messages ORDER BY queued_at DESC LIMIT 1"));

    public static Task<HttpResponseMessage> ActAsync(HttpClient client, Guid id, string verb, string? etag) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Messages}/{id}/{verb}", etag);

    /// <summary>The permissions the user's role holds are dropped and every cached access entry is evicted.</summary>
    public static async Task RevokeAllAsync(ApiFactory factory, Guid userId)
    {
        await factory.ExecuteAsync($"DELETE FROM identity.role_permissions WHERE role_id = (SELECT role_id FROM identity.users WHERE id = '{userId}')");
        await factory.Services.GetRequiredService<IAccessService>().BumpGenerationAsync(CancellationToken.None);
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["users", "roles", "perm"]);
    }

    public static async Task EvictTemplatesAsync(ApiFactory factory) =>
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["message-templates"]);

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();
}
