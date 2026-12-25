using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.RefreshSession;

/// <summary>
/// R21. Not an <c>ITransactionalCommand</c>: detecting a stolen token revokes the session and must commit even though the
/// caller gets an error. The rotation runs under a per-session advisory lock and always commits.
/// </summary>
internal sealed class RefreshSessionCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    ITokenService tokens,
    IEventPublisher events,
    IAuditTrail audit,
    IClock clock,
    IMfaPolicy mfaPolicy) : ICommandHandler<RefreshSessionCommand, SessionResult>
{
    public async ValueTask<Result<SessionResult>> Handle(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        var hash = tokens.HashRefreshToken(command.RefreshToken);
        var outcome = await unitOfWork.InTransactionAsync(
            async token => Result.Success(await RotateAsync(hash, token)), cancellationToken);

        var (session, error) = outcome.Value;
        return error is not null ? error : session!;
    }

    private async Task<(SessionResult? Session, Error? Error)> RotateAsync(byte[] hash, CancellationToken cancellationToken)
    {
        var peek = await db.RefreshTokens.AsNoTracking()
            .Where(t => t.TokenHash == hash)
            .Select(t => new { t.Id, t.SessionId })
            .FirstOrDefaultAsync(cancellationToken);
        if (peek is null)
        {
            return (null, AuthErrors.RefreshInvalid);
        }

        // Everything below is read after the lock, so two tabs refreshing together see the work of the first one.
        await locks.AcquireAsync($"session:{peek.SessionId}", cancellationToken);
        var now = clock.UtcNow;
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.Id == peek.Id, cancellationToken);
        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == peek.SessionId, cancellationToken);
        if (stored is null || session is null || !session.IsActive(now) || stored.IsExpired(now))
        {
            return (null, AuthErrors.RefreshInvalid);
        }

        var user = await db.Users
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(u => u.Overrides)
            .FirstOrDefaultAsync(u => u.Id == session.UserId && u.DeletedAt == null, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return (null, AuthErrors.RefreshInvalid);
        }

        if (!stored.MarkUsed(now) && !stored.IsTabRace(now))
        {
            // A token that was already rotated, shown again after the race window: assume it was copied. End the whole session.
            session.Revoke(SessionRevokeReason.ReuseDetected, null, now);
            await events.PublishSessionRevokedAsync(user.Id, session.Id, cancellationToken);
            audit.Security("session.revoke", user.Name, "رمز تجديد مستعمل مرة ثانية: أُلغيت الجلسة (reuse-detected)", user.Id, user.Name);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return (null, AuthErrors.RefreshInvalid);
        }

        session.Rotate(now);
        var next = tokens.NewRefreshToken();
        var issued = RefreshToken.Issue(session.Id, tokens.HashRefreshToken(next), now);
        db.RefreshTokens.Add(issued);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var access = tokens.IssueAccessToken(user.Id, session.Id, user.Name, now);
        return (new SessionResult(access.Token, access.ExpiresIn, user.ToMe(session.Id, mfaPolicy), next, issued.ExpiresAt), null);
    }
}
