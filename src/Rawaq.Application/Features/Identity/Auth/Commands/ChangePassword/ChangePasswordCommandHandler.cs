using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.ChangePassword;

/// <summary>
/// Runs in its own transaction (see the command): a wrong current password counts as a failed sign-in (same counter and timed
/// lock as the login), so a stolen access token cannot be used to guess the password.
/// </summary>
internal sealed class ChangePasswordCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    SessionRevoker revoker,
    IAuditTrail audit,
    IClock clock,
    IUserContext userContext) : ICommandHandler<ChangePasswordCommand>
{
    public async ValueTask<Result> Handle(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        if (userContext.UserId is not { } userId)
        {
            return AuthErrors.RefreshInvalid;
        }

        Error? refused = null;
        var outcome = await unitOfWork.InTransactionAsync(async token =>
        {
            refused = null;
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null, token);
            if (user is null)
            {
                refused = UserErrors.NotFound;
                return Result.Success();
            }

            var now = clock.UtcNow;
            if (user.IsTimeLocked(now))
            {
                hasher.BurnTime(command.CurrentPassword);
                refused = UserErrors.WrongPassword;
                return Result.Success();
            }

            if (!hasher.Verify(user.PasswordHash, command.CurrentPassword))
            {
                var locked = user.RegisterFailedLogin(now);
                audit.Security(
                    "password.change.failed",
                    user.Name,
                    "كلمة السر الحالية خاطئة عند تغيير كلمة السر" + (locked ? " - تم قفل الحساب مؤقتاً" : string.Empty),
                    user.Id,
                    user.Name);
                await unitOfWork.SaveChangesAsync(token);
                refused = UserErrors.WrongPassword;
                return Result.Success();
            }

            if (PasswordPolicy.FailedRules(command.NewPassword) is { Count: > 0 } failed)
            {
                refused = UserErrors.WeakPassword(failed);
                return Result.Success();
            }

            if (command.NewPassword == command.CurrentPassword)
            {
                refused = UserErrors.PasswordReused;
                return Result.Success();
            }

            user.SetPassword(hasher.Hash(command.NewPassword), now);
            await revoker.RevokeAllAsync(user.Id, SessionRevokeReason.PasswordChange, userContext.SessionId, token);
            audit.Security("password.change", user.Name, "تغيير كلمة السر");
            await unitOfWork.SaveChangesAsync(token);
            return Result.Success();
        }, cancellationToken);

        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        return refused is { } error ? error : Result.Success();
    }
}
