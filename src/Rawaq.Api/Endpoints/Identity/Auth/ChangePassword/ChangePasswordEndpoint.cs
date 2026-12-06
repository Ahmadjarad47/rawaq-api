using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.ChangePassword;

namespace Rawaq.Api.Endpoints.Identity.Auth.ChangePassword;

internal sealed class ChangePasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/change-password", async (ChangePasswordRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ChangePasswordCommand(request.CurrentPassword, request.NewPassword), ct)).ToHttpResult())
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithTags(IdentityTags.Auth)
            .WithSummary("تغيير كلمة السر (يلغي باقي الجلسات ويرفع إجبار التغيير)");
}
