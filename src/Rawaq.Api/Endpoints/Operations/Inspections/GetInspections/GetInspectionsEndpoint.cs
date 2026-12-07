using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Inspections.Queries.GetInspections;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Inspections.GetInspections;

internal sealed class GetInspectionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("inspections", async (Guid? orderId, string? outcome, DateOnly? from, DateOnly? to, string? include, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetInspectionsQuery(orderId, outcome, from, to, page ?? 1, pageSize ?? 50, include), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QualityView)
            .WithTags(OperationsTags.Inspections)
            .WithSummary("سجل الفحوصات (quality.view): orderId، outcome: pass|rework|reject، from وto (تاريخ الفحص)، include=results (نتائج كل فحص بنفس شكل التفاصيل بدون قراءة لكل فحص)، page وpageSize. الأحدث أولاً")
            .WithDescription("PagedList. كل صف: id, orderId, orderNo, customerName, date, inspector, outcome, defectsCount, stageBefore, stageAfter, notes, version، results (null بدون include=results). 400 على include غير معروف. مخزّنة 5 دقائق.");
}
