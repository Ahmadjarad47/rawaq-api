using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Queries.GetTechSurveys;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.GetTechSurveys;

internal sealed class GetTechSurveysEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("tech/surveys", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetTechSurveysQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: قياساتي (delivery.view): قياسات فرقي أو اللي عملتها")
            .WithDescription("{ items: SurveyListItem[] } (شكل 21) بدون الملغاة، المسودات بأي تاريخ والباقي من اليوم−60، الأحدث زيارةً أولاً، حتى 100.");
}
