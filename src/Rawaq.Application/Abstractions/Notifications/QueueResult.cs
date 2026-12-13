namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>The outcome, and for a message that exists: its id, channel (<c>manual</c>, <c>whatsapp</c>, <c>email</c>) and the wa.me link (manual and whatsapp only).</summary>
public sealed record QueueResult(QueueOutcome Outcome, Guid? MessageId, string? Channel, string? WaLink);
