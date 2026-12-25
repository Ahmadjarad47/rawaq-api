using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.DisableMfa;

namespace Rawaq.Api.Endpoints.Identity.Auth.DisableMfa;

internal sealed class DisableMfaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/mfa/disable", async (DisableMfaRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DisableMfaCommand(request.Password, request.Code), ct)).ToHttpResult())
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithTags(IdentityTags.Auth)
            .WithSummary("إيقاف التحقق بخطوتين (مرفوض للحسابات الملزمة)");
}
