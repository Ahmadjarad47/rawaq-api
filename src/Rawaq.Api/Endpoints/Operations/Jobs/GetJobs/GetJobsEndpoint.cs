using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Queries.GetJobs;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.GetJobs;

internal sealed class GetJobsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("jobs", async (DateOnly? week, DateOnly? from, DateOnly? to, Guid? teamId, string? status, Guid? orderId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetJobsQuery(week, from, to, teamId, status, orderId), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("مهام التوصيل والتركيب (delivery.view): week=YYYY-MM-DD (أي يوم ← أسبوعه من الأحد إلى السبت) أو from وto معاً (حتى 62 يوماً)، وبلا أي منها الأسبوع الحالي. teamId وstatus وorderId للتضييق")
            .WithDescription("مصفوفة بالتاريخ ثم الفترة. كل صف: id, orderId, orderNo, customerName, kind, teamId, date, window (am|pm), status (planned|on-the-way|done|failed), address, notes, completedAt, version. 400 على week مع from/to أو أحدهما فقط أو فترة أطول من 62 يوماً. مخزّنة 5 دقائق.");
}
