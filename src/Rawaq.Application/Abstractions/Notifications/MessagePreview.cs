namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>What queueing a message would do now: the outcome and, when there is a message, its channel, language, address and rendered text.</summary>
public sealed record MessagePreview(QueueOutcome Outcome, string? Channel, string Lang, string? ToEmail, string? Subject, string? Body);
