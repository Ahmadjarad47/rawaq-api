namespace Rawaq.Application.Features.Identity.Sessions.Common;

/// <summary>An active session. <c>Current</c> marks the one the caller is using.</summary>
public sealed record SessionResponse(
    Guid Id,
    Guid UserId,
    string UserName,
    string Device,
    string Browser,
    string? Ip,
    string? Location,
    DateTimeOffset StartedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt,
    bool Current);
