using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Queries.GetTechSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.GetTechSurvey;

internal sealed class GetTechSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("tech/surveys/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTechSurveyQuery(id), ct)).ToETagResult(response, s => s.Version))
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: قياس (delivery.view) + ETag")
            .WithDescription("نفس رد GET /surveys/{id} تبع 21. قياس مش لفرقي وما عملته ← 404 Survey.NotFound.");
}
