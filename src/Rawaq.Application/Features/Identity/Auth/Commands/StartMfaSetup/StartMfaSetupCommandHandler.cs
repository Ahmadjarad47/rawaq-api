using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.StartMfaSetup;

internal sealed class StartMfaSetupCommandHandler(Reauthentication reauthentication, IMfaSecretProtector protector, IQrCodeRenderer qr)
    : ICommandHandler<StartMfaSetupCommand, MfaSetupResponse>
{
    private const string Issuer = "Rawaq";

    public async ValueTask<Result<MfaSetupResponse>> Handle(StartMfaSetupCommand command, CancellationToken cancellationToken) =>
        await reauthentication.RunAsync(
            command.Password,
            command.Code,
            (user, _) =>
            {
                var secret = Totp.NewSecret();
                user.StartMfaSetup(protector.Protect(user.Id, secret));
                var uri = Totp.Uri(Issuer, user.Email, secret);
                return Task.FromResult(Result.Success(new MfaSetupResponse(Totp.ToBase32(secret), uri, qr.Svg(uri))));
            },
            cancellationToken);
}
