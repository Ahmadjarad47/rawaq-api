using System.Net;

namespace Rawaq.Application.Features.Identity.Sessions.Common;

/// <summary>What the session queries read from the database before it is shaped into a <see cref="SessionResponse"/>.</summary>
internal sealed record SessionRow(
    Guid Id,
    Guid UserId,
    string UserName,
    string Device,
    string Browser,
    IPAddress? Ip,
    string? Location,
    DateTimeOffset StartedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt)
{
    public SessionResponse ToResponse(Guid? currentSessionId) => new(
        Id, UserId, UserName, Device, Browser, Ip?.ToString(), Location, StartedAt, LastSeenAt, ExpiresAt, Id == currentSessionId);
}
