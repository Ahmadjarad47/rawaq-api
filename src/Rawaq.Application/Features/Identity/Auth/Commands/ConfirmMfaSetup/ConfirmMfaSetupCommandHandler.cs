using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.ConfirmMfaSetup;

internal sealed class ConfirmMfaSetupCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IUserContext userContext,
    IMfaSecretProtector protector,
    SessionRevoker revoker,
    IAuditTrail audit,
    IClock clock) : ICommandHandler<ConfirmMfaSetupCommand, RecoveryCodesResponse>
{
    public async ValueTask<Result<RecoveryCodesResponse>> Handle(ConfirmMfaSetupCommand command, CancellationToken cancellationToken)
    {
        var user = await db.Users.WithAccess().FirstOrDefaultAsync(u => u.Id == userContext.UserId && u.DeletedAt == null, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (user.MfaPendingSecret is null || protector.Unprotect(user.Id, user.MfaPendingSecret) is not { } secret)
        {
            return AuthErrors.MfaNotStarted;
        }

        if (Totp.Match(secret, RecoveryCodes.Normalize(command.Code), clock.UtcNow, lastUsedStep: 0) is not { } step)
        {
            return AuthErrors.MfaCodeWrong;
        }

        var codes = RecoveryCodes.Generate();
        user.EnableMfa(step, codes.Select(RecoveryCodes.Hash));
        await revoker.RevokeAllAsync(user.Id, SessionRevokeReason.MfaChange, userContext.SessionId, cancellationToken);
        audit.Security("mfa.enable", user.Name, "تفعيل التحقق بخطوتين");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RecoveryCodesResponse(codes);
    }
}
