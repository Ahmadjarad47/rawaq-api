using System.Net;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Auditing;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.Login;

/// <summary>
/// Not an <c>ITransactionalCommand</c> on purpose: a failed sign-in must still be saved (failure counter, lock, audit row).
/// The attempt runs in its own transaction under a per-e-mail advisory lock (so parallel guesses count one by one) and
/// always commits; the outcome is turned into a Result afterwards.
/// </summary>
internal sealed class LoginCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IPasswordHasher hasher,
    ITokenService tokens,
    IAuditTrail audit,
    IClock clock,
    IUserContext userContext,
    MfaVerifier mfa,
    IMfaPolicy mfaPolicy) : ICommandHandler<LoginCommand, SessionResult>
{
    private const string FailedAction = "login.failed";

    public async ValueTask<Result<SessionResult>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var email = EmailRules.Normalize(command.Email);
        var outcome = await unitOfWork.InTransactionAsync(
            async token => Result.Success(await AttemptAsync(email, command, token)), cancellationToken);

        var attempt = outcome.Value;
        return attempt.Error is { } error ? error : attempt.Session!;
    }

    private async Task<LoginAttempt> AttemptAsync(string email, LoginCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync($"login:{email}", cancellationToken);

        var user = await db.Users
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(u => u.Overrides)
            .FirstOrDefaultAsync(u => u.Email == email && u.DeletedAt == null, cancellationToken);

        if (user is null)
        {
            hasher.BurnTime(command.Password);
            audit.Security(FailedAction, email, "بريد غير معروف أو حساب مؤرشف");
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return LoginAttempt.Fail(AuthErrors.InvalidCredentials);
        }

        var now = clock.UtcNow;

        // A timed lock answers like any wrong password, without looking at the password (nothing leaks, nothing more is counted),
        // but only to clients that failed on this account lately: the lock is keyed on (account, client), so a stranger who types
        // five wrong passwords cannot keep the real user out. A client with no recent failure gets the normal check below.
        if (user.IsTimeLocked(now) && await FailedLatelyFromThisClientAsync(user.Id, now, cancellationToken))
        {
            hasher.BurnTime(command.Password);
            audit.Security(FailedAction, user.Name, "الحساب مقفول مؤقتاً", user.Id, user.Name);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return LoginAttempt.Fail(AuthErrors.InvalidCredentials);
        }

        if (!hasher.Verify(user.PasswordHash, command.Password))
        {
            var locked = user.RegisterFailedLogin(now);
            audit.Security(
                FailedAction,
                user.Name,
                $"محاولة دخول فاشلة ({user.FailedLogins}/{User.MaxFailedLogins})" + (locked ? " - تم قفل الحساب مؤقتاً" : string.Empty),
                user.Id,
                user.Name);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return LoginAttempt.Fail(AuthErrors.InvalidCredentials);
        }

        // R4: only someone who knows the password learns that the account is suspended or locked.
        if (user.EnsureCanSignIn() is { IsFailure: true } blocked)
        {
            audit.Security(FailedAction, user.Name, blocked.Error == AuthErrors.AccountLocked ? "الحساب مقفول" : "الحساب موقوف", user.Id, user.Name);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return LoginAttempt.Fail(blocked.Error);
        }

        // R23: the second step. Asking for it is not a failure; a wrong code counts exactly like a wrong password.
        var usedRecoveryCode = false;
        if (user.MfaEnabled)
        {
            if (string.IsNullOrWhiteSpace(command.Code))
            {
                return LoginAttempt.Fail(AuthErrors.MfaRequired);
            }

            if (!mfa.Verify(user, command.Code, now, out usedRecoveryCode))
            {
                var locked = user.RegisterFailedLogin(now);
                audit.Security(FailedAction, user.Name, "رمز التحقق بخطوتين خاطئ" + (locked ? " - تم قفل الحساب مؤقتاً" : string.Empty), user.Id, user.Name);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return LoginAttempt.Fail(AuthErrors.MfaInvalid);
            }
        }

        user.RegisterSuccessfulLogin(now);
        var (device, browser) = UserAgentParser.Parse(command.UserAgent);
        var session = Session.Start(
            user.Id, device, browser, command.UserAgent ?? string.Empty, IPAddress.TryParse(userContext.IpAddress, out var ip) ? ip : null, now);
        var refreshToken = tokens.NewRefreshToken();
        var stored = RefreshToken.Issue(session.Id, tokens.HashRefreshToken(refreshToken), now);
        db.Sessions.Add(session);
        db.RefreshTokens.Add(stored);
        audit.Security("login", user.Name, usedRecoveryCode ? $"تسجيل دخول ناجح برمز احتياطي (بقي {user.MfaRecoveryHashes.Length})" : "تسجيل دخول ناجح", user.Id, user.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var access = tokens.IssueAccessToken(user.Id, session.Id, user.Name, now);
        return LoginAttempt.Ok(new SessionResult(access.Token, access.ExpiresIn, user.ToMe(session.Id, mfaPolicy), refreshToken, stored.ExpiresAt));
    }

    /// <summary>
    /// True when this client address has a failed sign-in on the account within the longest lock (the audit rows carry the address),
    /// or when the address is unknown (then every client is treated as the one that failed, as before).
    /// </summary>
    private async Task<bool> FailedLatelyFromThisClientAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!IPAddress.TryParse(userContext.IpAddress, out var ip))
        {
            return true;
        }

        var since = now - User.MaxLockDuration;
        return await db.AuditLog.AsNoTracking().AnyAsync(
            a => a.ActorId == userId && a.At >= since && a.Action == FailedAction && a.Category == AuditLogEntry.SecurityCategory && a.Ip == ip,
            cancellationToken);
    }
}
