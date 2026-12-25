using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.ConfirmMfaSetup;

namespace Rawaq.Api.Endpoints.Identity.Auth.ConfirmMfaSetup;

internal sealed class ConfirmMfaSetupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/mfa/confirm", async (ConfirmMfaSetupRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ConfirmMfaSetupCommand(request.Code), ct)).ToHttpResult())
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithTags(IdentityTags.Auth)
            .WithSummary("تأكيد الربط بأول رمز: بيتفعّل التحقق بخطوتين وبترجع الرموز الاحتياطية مرة وحدة");
}
