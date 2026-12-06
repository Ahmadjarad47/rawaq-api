using Mediator;
using Rawaq.Api.Endpoints.Identity.Auth.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Commands.Logout;

namespace Rawaq.Api.Endpoints.Identity.Auth.Logout;

internal sealed class LogoutEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("auth/logout", async (HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new LogoutCommand(), ct);
                SessionCookie.Delete(response);
                return result.ToHttpResult();
            })
            .WithTags(IdentityTags.Auth)
            .WithSummary("تسجيل الخروج: إلغاء الجلسة الحالية ومسح الـ cookie");
}
