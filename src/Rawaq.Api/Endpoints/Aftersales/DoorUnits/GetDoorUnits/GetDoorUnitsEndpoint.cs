using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;
using Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnits;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.GetDoorUnits;

internal sealed class GetDoorUnitsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("door-units", async (Guid? orderId, string? q, string? warranty, Guid? teamId, bool? active, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetDoorUnitsQuery(new DoorUnitFilter(orderId, q, warranty, teamId, active), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("الأبواب المركّبة (aftersales.view). orderId، q (كود الباب أو اسم العميل أو هاتفه)، warranty: active|expired، teamId، active: true|false (الأبواب الفعّالة أو الموقوفة)")
            .WithDescription("كل صف: id, code, orderId, orderNo, customerName, productName, productNameEn, installedOn, warrantyEndsOn, warrantyActive, nextMaintenanceOn, openTickets, active. الأحدث تركيباً أولاً. pageSize حتى 200.");
}
