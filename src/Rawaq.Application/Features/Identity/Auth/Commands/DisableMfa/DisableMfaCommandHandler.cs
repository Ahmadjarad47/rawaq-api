using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.DisableMfa;

internal sealed class DisableMfaCommandHandler(Reauthentication reauthentication, IMfaPolicy policy, IAuditTrail audit) : ICommandHandler<DisableMfaCommand>
{
    public async ValueTask<Result> Handle(DisableMfaCommand command, CancellationToken cancellationToken)
    {
        var result = await reauthentication.RunAsync<bool>(
            command.Password,
            command.Code,
            (user, _) =>
            {
                if (!user.MfaEnabled)
                {
                    return Task.FromResult<Result<bool>>(AuthErrors.MfaNotEnabled);
                }

                if (policy.Enforced && user.MfaMandatory)
                {
                    return Task.FromResult<Result<bool>>(AuthErrors.MfaMandatory);
                }

                user.DisableMfa();
                audit.Security("mfa.disable", user.Name, "إيقاف التحقق بخطوتين");
                return Task.FromResult(Result.Success(true));
            },
            cancellationToken);
        return result.IsFailure ? result.Error : Result.Success();
    }
}
