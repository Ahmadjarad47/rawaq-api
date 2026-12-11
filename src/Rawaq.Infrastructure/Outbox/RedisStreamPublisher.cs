using System.Text.Json;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Events;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Outbox;

/// <summary>
/// <c>XADD rawaq:events MAXLEN ~ 20000 * ...</c> in one pipeline. Entry fields: <c>t</c> (type), <c>topic</c>, <c>id</c>, <c>action</c>,
/// <c>v</c>, <c>at</c>, <c>perm</c> (permission needed to receive it, computed here from the topic table), <c>uid</c> (target user),
/// <c>data</c> (json) and <c>eid</c> (the outbox id, for idempotent clients).
/// </summary>
public sealed class RedisStreamPublisher(IConnectionMultiplexer redis, IOptions<EventsOptions> options) : IStreamPublisher
{
    public async Task PublishAsync(IReadOnlyList<OutboxRow> rows, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var batch = redis.GetDatabase().CreateBatch();
        var tasks = rows.Select(row => batch.StreamAddAsync(
            settings.StreamKey, Fields(row), messageId: null, maxLength: settings.StreamMaxLength, useApproximateMaxLength: true)).ToList();

        batch.Execute();
        await Task.WhenAll(tasks).WaitAsync(cancellationToken);
    }

    internal static NameValueEntry[] Fields(OutboxRow row)
    {
        using var document = JsonDocument.Parse(row.Payload);
        var payload = document.RootElement;

        string Text(string name) => payload.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString()
            : string.Empty;

        var topic = Text("topic");
        var permission = row.Type == OutboxTypes.Notification
            ? Text("permission")
            : row.Type == OutboxTypes.Change || row.Type == OutboxTypes.Activity
            ? TopicPermissions.PermissionFor(topic) ?? string.Empty
            : string.Empty;

        return
        [
            new("t", row.Type),
            new("topic", topic),
            new("id", Text("id")),
            new("action", Text("action")),
            new("v", Text("version")),
            new("at", Text("at")),
            new("perm", permission),
            new("uid", Text("targetUserId")),
            new("data", payload.TryGetProperty("data", out var data) && data.ValueKind != JsonValueKind.Null ? data.GetRawText() : string.Empty),
            new("eid", row.Id.ToString()),
        ];
    }
}
