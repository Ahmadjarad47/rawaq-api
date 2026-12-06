using StackExchange.Redis;

namespace Rawaq.Infrastructure.Events;

/// <summary>An entry of the <c>rawaq:events</c> stream. <see cref="Id"/> is the stream id, used as the SSE event id.</summary>
public sealed record StreamEvent(
    string Id,
    string Type,
    string Topic,
    string EntityId,
    string Action,
    string Version,
    string At,
    string? Permission,
    Guid? TargetUserId,
    string? Data,
    string EventId)
{
    internal static StreamEvent From(string id, NameValueEntry[] fields)
    {
        string Field(string name) => fields.FirstOrDefault(f => f.Name == name).Value.ToString();
        string? Optional(string name) => Field(name) is { Length: > 0 } text ? text : null;

        return new StreamEvent(
            id,
            Field("t"),
            Field("topic"),
            Field("id"),
            Field("action"),
            Field("v"),
            Field("at"),
            Optional("perm"),
            Guid.TryParse(Field("uid"), out var uid) ? uid : null,
            Optional("data"),
            Field("eid"));
    }
}
