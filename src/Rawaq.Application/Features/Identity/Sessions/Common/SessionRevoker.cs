using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Sessions.Common;

/// <summary>
/// Ends sessions and tells the affected user's open event streams (<c>session-revoked</c>, targeted at that user). Runs inside
/// the calling command's transaction: nothing is saved here, the caller saves once. Cache entries of a revoked session are
/// evicted through the ChangeMap (the session row is a tracked change).
/// </summary>
internal sealed class SessionRevoker(IApplicationDbContext db, IClock clock, IUserContext user, IEventPublisher events)
{
    /// <summary>Revokes one session (already revoked ones are skipped) and notifies its user. Returns whether it was revoked.</summary>
    public async Task<bool> RevokeAsync(Session session, SessionRevokeReason reason, CancellationToken cancellationToken)
    {
        if (!session.Revoke(reason, user.UserId, clock.UtcNow))
        {
            return false;
        }

        await events.PublishSessionRevokedAsync(session.UserId, session.Id, cancellationToken);
        return true;
    }

    /// <summary>
    /// Revokes every active session of the user. One event with <c>sessionId: null</c> tells the front end to sign out
    /// everywhere; when a session is kept (<paramref name="exceptSessionId"/>) each revoked session gets its own event instead.
    /// Returns how many were revoked.
    /// </summary>
    public async Task<int> RevokeAllAsync(
        Guid userId, SessionRevokeReason reason, Guid? exceptSessionId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var sessions = await db.Sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.Id != exceptSessionId)
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(reason, user.UserId, now);
        }

        if (exceptSessionId is null)
        {
            await events.PublishSessionRevokedAsync(userId, null, cancellationToken);
        }
        else
        {
            foreach (var session in sessions)
            {
                await events.PublishSessionRevokedAsync(userId, session.Id, cancellationToken);
            }
        }

        return sessions.Count;
    }
}
