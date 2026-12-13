using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyCounts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.GetSurveyCounts;

internal sealed class GetSurveyCountsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("surveys/counts", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetSurveyCountsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("عدّادات القياسات (quotes.view): { all, draft, submitted, converted, cancelled, today } وtoday زيارات اليوم بدون الملغاة");
}
