using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Auth.Commands.Login;

/// <summary>What one sign-in attempt came to; carried out of the transaction so a failure is committed too.</summary>
internal sealed record LoginAttempt(SessionResult? Session, Error? Error)
{
    public static LoginAttempt Ok(SessionResult session) => new(session, null);

    public static LoginAttempt Fail(Error error) => new(null, error);
}
