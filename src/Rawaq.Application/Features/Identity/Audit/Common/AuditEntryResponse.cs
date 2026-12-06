namespace Rawaq.Application.Features.Identity.Audit.Common;

/// <summary>One audit row as the front end shows it (before and after values stay on the server side).</summary>
public sealed record AuditEntryResponse(
    Guid Id,
    DateTimeOffset At,
    Guid? ActorId,
    string? ActorName,
    string Action,
    string? Target,
    string? Details,
    string Category);
