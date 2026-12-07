using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Quality.Queries.GetQualityQueue;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Quality.GetQualityQueue;

internal sealed class GetQualityQueueEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("quality/queue", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetQualityQueueQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QualityView)
            .WithTags(OperationsTags.Quality)
            .WithSummary("طابور الجودة (quality.view): الطلبات الفعّالة في المرحلة 2 بترتيب الاستحقاق")
            .WithDescription("[{orderId, orderNo, customerName, doors, dueDate, rejects}] حيث rejects عدد فحوصات الرفض السابقة للطلب. مخزّن 5 دقائق.");
}
