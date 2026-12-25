using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.RegenerateRecoveryCodes;

internal sealed class RegenerateRecoveryCodesCommandHandler(Reauthentication reauthentication, IAuditTrail audit)
    : ICommandHandler<RegenerateRecoveryCodesCommand, RecoveryCodesResponse>
{
    public async ValueTask<Result<RecoveryCodesResponse>> Handle(RegenerateRecoveryCodesCommand command, CancellationToken cancellationToken) =>
        await reauthentication.RunAsync<RecoveryCodesResponse>(
            command.Password,
            command.Code,
            (user, _) =>
            {
                if (!user.MfaEnabled)
                {
                    return Task.FromResult<Result<RecoveryCodesResponse>>(AuthErrors.MfaNotEnabled);
                }

                var codes = RecoveryCodes.Generate();
                user.ReplaceRecoveryCodes(codes.Select(RecoveryCodes.Hash));
                audit.Security("mfa.recovery-codes", user.Name, "إنشاء رموز احتياطية جديدة");
                return Task.FromResult(Result.Success(new RecoveryCodesResponse(codes)));
            },
            cancellationToken);
}
