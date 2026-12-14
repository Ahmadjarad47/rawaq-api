using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Queries.GetTechVisit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.GetTechVisit;

internal sealed class GetTechVisitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("tech/visits/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTechVisitQuery(id), ct)).ToETagResult(response, v => v.Version))
            .RequireAuthorization(Permissions.DeliveryView, Permissions.AftersalesView)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: زيارة صيانة لفرقي (delivery.view + aftersales.view) + ETag")
            .WithDescription("التذكرة، عنوان الطلب ورابط الخريطة، جهة الاتصال (واتساب)، الباب والضمان، ملاحظة الحل، الصور والتوقيع، canComplete، fieldNotes. زيارة مش scheduled/done أو لفريق تاني ← 404 ServiceTicket.NotFound.");
}
