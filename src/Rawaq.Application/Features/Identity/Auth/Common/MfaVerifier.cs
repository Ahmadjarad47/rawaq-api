using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>R23: checks the second step (a code of the app, or a recovery code) and spends it, so neither works twice. The caller saves.</summary>
internal sealed class MfaVerifier(IMfaSecretProtector protector)
{
    public bool Verify(User user, string code, DateTimeOffset now, out bool usedRecoveryCode)
    {
        usedRecoveryCode = false;
        var plain = RecoveryCodes.Normalize(code);
        if (plain.Length == RecoveryCodes.Length)
        {
            return usedRecoveryCode = user.UseRecoveryCode(RecoveryCodes.Hash(plain));
        }

        if (user.MfaSecret is null
            || protector.Unprotect(user.Id, user.MfaSecret) is not { } secret
            || Totp.Match(secret, plain, now, user.MfaLastStep) is not { } step)
        {
            return false;
        }

        user.UseMfaStep(step);
        return true;
    }
}
