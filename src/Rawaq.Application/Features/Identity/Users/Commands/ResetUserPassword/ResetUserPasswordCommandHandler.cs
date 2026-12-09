using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.ResetUserPassword;

internal sealed class ResetUserPasswordCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IPasswordHasher hasher, SessionRevoker revoker, IAuditTrail audit, IClock clock)
    : ICommandHandler<ResetUserPasswordCommand, ResetPasswordResponse>
{
    public async ValueTask<Result<ResetPasswordResponse>> Handle(ResetUserPasswordCommand command, CancellationToken cancellationToken)
    {
        var loaded = await db.LoadForUpdateAsync(command.Id, command.ExpectedVersion, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var user = loaded.Value;
        if (await guards.EnsureCanManageAsync(user, cancellationToken) is { IsFailure: true } cannotManage)
        {
            return cannotManage.Error;
        }

        var temporary = PasswordPolicy.GenerateTemporary();
        user.ResetPassword(hasher.Hash(temporary), clock.UtcNow);
        await revoker.RevokeAllAsync(user.Id, SessionRevokeReason.PasswordReset, null, cancellationToken);

        // Never the password itself, in any detail.
        audit.Security("password.reset", user.Name, "إعادة تعيين كلمة السر من المدير");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ResetPasswordResponse(temporary, user.Version);
    }
}
