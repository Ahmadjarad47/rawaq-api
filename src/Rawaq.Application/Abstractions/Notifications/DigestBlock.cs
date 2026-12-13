namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>One section of the morning digest: a title, the lines under it, an optional link into the admin, and how loud it is.</summary>
public sealed record DigestBlock(string Code, int Order, LocalizedText Title, IReadOnlyList<LocalizedText> Lines, string? Link, NotificationSeverity Severity);
