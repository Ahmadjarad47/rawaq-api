using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.StartMfaSetup;

namespace Rawaq.Api.Endpoints.Identity.Auth.StartMfaSetup;

internal sealed class StartMfaSetupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/mfa/setup", async (StartMfaSetupRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new StartMfaSetupCommand(request.Password, request.Code), ct)).ToHttpResult())
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithTags(IdentityTags.Auth)
            .WithSummary("بدء ربط تطبيق المصادقة: سر جديد ورمز QR (وإذا في تطبيق مربوط لازم رمزه كمان)");
}
