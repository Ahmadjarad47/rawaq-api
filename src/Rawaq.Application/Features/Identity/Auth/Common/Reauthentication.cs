using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>
/// R23: changing the two-step sign-in asks for the password again, and for a code when one is linked, so a stolen session cannot do it.
/// A wrong one counts like a failed sign-in (same counter and timed lock) and that count is saved, then the change does not run.
/// </summary>
internal sealed class Reauthentication(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IPasswordHasher hasher,
    MfaVerifier verifier,
    IAuditTrail audit,
    IClock clock,
    IUserContext userContext)
{
    public async Task<Result<T>> RunAsync<T>(
        string password, string? code, Func<User, CancellationToken, Task<Result<T>>> change, CancellationToken cancellationToken)
    {
        if (userContext.UserId is not { } userId)
        {
            return AuthErrors.RefreshInvalid;
        }

        Error? refused = null;
        var outcome = await unitOfWork.InTransactionAsync<Result<T?>>(async token =>
        {
            refused = null;
            await locks.AcquireAsync($"mfa:{userId}", token);
            var user = await db.Users.WithAccess().FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null, token);
            if (user is null)
            {
                return UserErrors.NotFound;
            }

            refused = Check(user, password, code);
            if (refused is not null)
            {
                await unitOfWork.SaveChangesAsync(token);
                return Result.Success<T?>(default);
            }

            var changed = await change(user, token);
            if (changed.IsFailure)
            {
                return changed.Error;
            }

            await unitOfWork.SaveChangesAsync(token);
            return Result.Success<T?>(changed.Value);
        }, cancellationToken);

        return refused is { } error ? error : outcome.IsFailure ? outcome.Error : outcome.Value!;
    }

    private Error? Check(User user, string password, string? code)
    {
        var now = clock.UtcNow;
        if (user.IsTimeLocked(now))
        {
            hasher.BurnTime(password);
            return UserErrors.WrongPassword;
        }

        Error? error = null;
        if (!hasher.Verify(user.PasswordHash, password))
        {
            error = UserErrors.WrongPassword;
        }
        else if (user.MfaEnabled && !verifier.Verify(user, code ?? string.Empty, now, out _))
        {
            error = AuthErrors.MfaCodeWrong;
        }

        if (error is not null)
        {
            var locked = user.RegisterFailedLogin(now);
            audit.Security(
                "mfa.change.failed",
                user.Name,
                "كلمة سر أو رمز خاطئ عند تغيير التحقق بخطوتين" + (locked ? " - تم قفل الحساب مؤقتاً" : string.Empty),
                user.Id,
                user.Name);
        }

        return error;
    }
}
