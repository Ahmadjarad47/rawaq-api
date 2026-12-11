using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveys;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.GetSurveys;

internal sealed class GetSurveysEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("surveys", async (
                string? status, Guid? teamId, Guid? customerId, DateOnly? from, DateOnly? to, string? q, string? sort, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSurveysQuery(new SurveyFilter(status, teamId, customerId, from, to, q, sort), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("قائمة القياسات الميدانية (quotes.view). status: draft|submitted|converted|cancelled|all، teamId، customerId، from وto (تاريخ الزيارة)، q (الرقم والاسم والهاتف والعنوان)، sort: visit|newest")
            .WithDescription("كل صف: id, no, contactName, phone, address, visitDate, teamName, surveyor, status, openingsCount, doorCount, quotes [{ id, no }], version. pageSize حتى 200.");
}
