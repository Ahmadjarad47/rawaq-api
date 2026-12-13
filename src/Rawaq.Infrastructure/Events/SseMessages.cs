using System.Text.Json;
using Rawaq.Application.Abstractions.Events;

namespace Rawaq.Infrastructure.Events;

/// <summary>Turns a stream entry into the SSE event name and JSON data of spec 00 section 4.5.</summary>
public static class SseMessages
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static (string EventType, string Data) From(StreamEvent e)
    {
        var version = uint.TryParse(e.Version, out var v) ? v : 0u;
        object? data = e.Data is null ? null : JsonSerializer.Deserialize<JsonElement>(e.Data);

        return e.Type switch
        {
            OutboxTypes.Activity => ("activity", Serialize(new { eventId = e.EventId, topic = e.Topic, id = e.EntityId, action = e.Action, version, at = e.At, data })),
            OutboxTypes.Notification => ("notification", Serialize(new { eventId = e.EventId, topic = e.Topic, id = e.EntityId, action = e.Action, version, at = e.At, data })),
            OutboxTypes.SessionRevoked => ("session-revoked", Serialize(new { sessionId = SessionId(e) })),
            _ => ("change", Serialize(new { eventId = e.EventId, topic = e.Topic, id = e.EntityId, action = e.Action, version, at = e.At })),
        };
    }

    public static string Empty => "{}";

    private static string Serialize(object value) => JsonSerializer.Serialize(value, Json);

    private static string? SessionId(StreamEvent e)
    {
        if (e.Data is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(e.Data);
        return document.RootElement.TryGetProperty("sessionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
    }
}
