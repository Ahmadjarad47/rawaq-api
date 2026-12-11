namespace Rawaq.Application.Abstractions.Events;

/// <summary>The payload of an <c>outbox.messages</c> row (camelCase JSON). The row id is the event id.</summary>
public sealed record ChangeNotification(
    string Topic,
    Guid Id,
    string Action,
    uint Version,
    DateTimeOffset At,
    Guid? ActorId,
    Guid? TargetUserId = null,
    object? Data = null,
    string? Permission = null);

public static class ChangeActions
{
    public const string Created = "created";
    public const string Updated = "updated";
    public const string Deleted = "deleted";
}

public static class OutboxTypes
{
    public const string Change = "change";
    public const string Activity = "activity";
    public const string SessionRevoked = "session-revoked";
    public const string Notification = "notification";
}
