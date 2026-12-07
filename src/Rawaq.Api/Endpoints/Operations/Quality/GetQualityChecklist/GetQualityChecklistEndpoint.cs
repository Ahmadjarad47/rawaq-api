using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Quality.Queries.GetQualityChecklist;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Quality.GetQualityChecklist;

internal sealed class GetQualityChecklistEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("quality/checklist", async (Guid? orderId, ISender sender, CancellationToken ct) => (await sender.Send(new GetQualityChecklistQuery(orderId), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QualityView)
            .WithTags(OperationsTags.Quality)
            .WithSummary("قائمة فحص طلب (quality.view): orderId مطلوب")
            .WithDescription("[{code, ar, en, category}]: البنود الفعّالة العامة وبنود نوع أبواب الطلب أو مادتها (PVC/WPVC) بترتيب بنود الفحص. 400 على orderId، 404 Order.NotFound. مخزّن 5 دقائق.");
}
