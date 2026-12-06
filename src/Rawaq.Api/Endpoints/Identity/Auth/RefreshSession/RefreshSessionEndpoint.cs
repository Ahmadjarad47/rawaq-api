using Mediator;
using Rawaq.Api.Endpoints.Identity.Auth.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.RefreshSession;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Auth.RefreshSession;

internal sealed class RefreshSessionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/refresh", async (HttpContext http, ISender sender, CancellationToken ct) =>
                SessionCookie.Read(http.Request) is { Length: > 0 } token
                    ? (await sender.Send(new RefreshSessionCommand(token), ct)).ToSessionResult(http.Response)
                    : AuthErrors.RefreshInvalid.ToProblem())
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(IdentityTags.Auth)
            .WithSummary("تجديد الجلسة")
            .WithDescription("يقرأ rawaq_rt ويدوّره: رمز جديد ورمز وصول جديد. رمز قديم بعد 10 ثوان من أول استعمال يُلغي الجلسة (reuse-detected).");
}
