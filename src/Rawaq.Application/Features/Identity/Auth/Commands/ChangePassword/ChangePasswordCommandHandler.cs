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

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (!hasher.Verify(user.PasswordHash, command.CurrentPassword))
        {
            return UserErrors.WrongPassword;
        }

        if (PasswordPolicy.FailedRules(command.NewPassword) is { Count: > 0 } failed)
        {
            return UserErrors.WeakPassword(failed);
        }

        if (command.NewPassword == command.CurrentPassword)
        {
            return UserErrors.PasswordReused;
        }

        user.SetPassword(hasher.Hash(command.NewPassword), clock.UtcNow);
        await revoker.RevokeAllAsync(user.Id, SessionRevokeReason.PasswordChange, userContext.SessionId, cancellationToken);
        audit.Security("password.change", user.Name, "تغيير كلمة السر");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
