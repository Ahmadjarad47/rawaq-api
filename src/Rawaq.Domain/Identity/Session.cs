using System.Net;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>
/// One sign-in of one user on one device (<c>identity.sessions</c>): the refresh tokens rotate inside it and an access token
/// is only good while it lives. Revoking it signs that device out at once. Not audited row by row (login and revoke events are).
/// </summary>
public sealed class Session : Entity
{
    /// <summary>The refresh token slides: every rotation pushes the expiry this far ahead.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private Session()
    {
    }

    public Guid UserId { get; private set; }

    public string Device { get; private set; } = string.Empty;

    public string Browser { get; private set; } = string.Empty;

    public string UserAgent { get; private set; } = string.Empty;

    public IPAddress? Ip { get; private set; }

    /// <summary>Always empty: there is no geo-IP lookup.</summary>
    public string? Location { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? RevokedBy { get; private set; }

    public SessionRevokeReason? RevokeReason { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public static Session Start(Guid userId, string device, string browser, string userAgent, IPAddress? ip, DateTimeOffset now) =>
        new()
        {
            UserId = userId,
            Device = device,
            Browser = browser,
            UserAgent = userAgent.Length > 400 ? userAgent[..400] : userAgent,
            Ip = ip,
            StartedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + Lifetime,
        };

    /// <summary>A refresh rotation: records the activity and slides the expiry.</summary>
    public void Rotate(DateTimeOffset now)
    {
        LastSeenAt = now;
        ExpiresAt = now + Lifetime;
    }

    /// <summary>Ends the session. Returns false (and changes nothing) when it was already revoked.</summary>
    public bool Revoke(SessionRevokeReason reason, Guid? by, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return false;
        }

        RevokedAt = now;
        RevokedBy = by;
        RevokeReason = reason;
        return true;
    }
}
