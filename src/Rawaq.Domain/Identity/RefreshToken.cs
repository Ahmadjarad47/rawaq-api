using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>
/// One link of a session's rotating refresh-token chain (<c>identity.refresh_tokens</c>). Only the SHA-256 of the token is stored.
/// R21: a used token shown again within <see cref="RaceWindow"/> is two tabs racing (it rotates normally); later it is theft.
/// </summary>
public sealed class RefreshToken : Entity
{
    /// <summary>R21: how long after its first use a token still counts as a tab race.</summary>
    public static readonly TimeSpan RaceWindow = TimeSpan.FromSeconds(10);

    private RefreshToken()
    {
    }

    public Guid SessionId { get; private set; }

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static RefreshToken Issue(Guid sessionId, byte[] tokenHash, DateTimeOffset now) =>
        new() { SessionId = sessionId, TokenHash = tokenHash, CreatedAt = now, ExpiresAt = now + Session.Lifetime };

    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;

    /// <summary>First use of an unused token. Returns false when it was already used.</summary>
    public bool MarkUsed(DateTimeOffset now)
    {
        if (UsedAt is not null)
        {
            return false;
        }

        UsedAt = now;
        return true;
    }

    /// <summary>R21: used before, but only just: a second tab with the same cookie.</summary>
    public bool IsTabRace(DateTimeOffset now) => UsedAt is { } used && now - used <= RaceWindow;
}
