using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Queries.GetReadyToSchedule;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.GetReadyToSchedule;

internal sealed class GetReadyToScheduleEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("jobs/ready-to-schedule", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetReadyToScheduleQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("طلبات جاهزة للجدولة (delivery.view): فعّالة في المرحلة 3 (توصيل) أو 4 (تركيب) بلا مهمة قائمة من النوع")
            .WithDescription("[{orderId, orderNo, customerName, site, dueDate, stage, kind: delivery|installation}] بترتيب الاستحقاق. المهمة الفاشلة لا تحجز الدور. مخزّنة 5 دقائق.");
}
