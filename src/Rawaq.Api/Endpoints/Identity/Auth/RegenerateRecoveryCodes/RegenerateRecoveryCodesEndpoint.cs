using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.RegenerateRecoveryCodes;

namespace Rawaq.Api.Endpoints.Identity.Auth.RegenerateRecoveryCodes;

internal sealed class RegenerateRecoveryCodesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/mfa/recovery-codes", async (RegenerateRecoveryCodesRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RegenerateRecoveryCodesCommand(request.Password, request.Code), ct)).ToHttpResult())
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithTags(IdentityTags.Auth)
            .WithSummary("رموز احتياطية جديدة (القديمة بتبطل)");
}
