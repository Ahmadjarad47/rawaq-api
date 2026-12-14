using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Queries.GetTechMe;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.GetTechMe;

internal sealed class GetTechMeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("tech/me", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetTechMeQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: مين أنا وفرقي (delivery.view)")
            .WithDescription("{ id, name, nameEn, email, today, teams:[{id, name, nameEn, kind, members}], can:{editJobs, viewVisits, editVisits}, signature:{delivery, installation} }. الفرق = الفرق الفعّالة المربوط فيها المستخدم (16)؛ بدون ربط ← teams: [].");
}
