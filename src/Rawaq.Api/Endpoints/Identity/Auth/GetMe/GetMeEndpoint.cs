using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Queries.GetMe;

namespace Rawaq.Api.Endpoints.Identity.Auth.GetMe;

internal sealed class GetMeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("auth/me", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetMeQuery(), ct)).ToHttpResult())
            .WithTags(IdentityTags.Auth)
            .WithSummary("المستخدم الحالي مع دوره وقائمة صلاحياته الفعّالة");
}
