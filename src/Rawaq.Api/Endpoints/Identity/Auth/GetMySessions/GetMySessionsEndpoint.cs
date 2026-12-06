using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Auth.Queries.GetMySessions;

namespace Rawaq.Api.Endpoints.Identity.Auth.GetMySessions;

internal sealed class GetMySessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("auth/sessions", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetMySessionsQuery(), ct)).ToHttpResult())
            .WithTags(IdentityTags.Auth)
            .WithSummary("جلساتي النشطة (الحالية فيها current: true)");
}
