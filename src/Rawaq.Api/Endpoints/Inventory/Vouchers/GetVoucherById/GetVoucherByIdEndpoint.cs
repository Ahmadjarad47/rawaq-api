using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVoucherById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.GetVoucherById;

internal sealed class GetVoucherByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("vouchers/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetVoucherByIdQuery(id), ct)).ToETagResult(response, v => v.Version))
            .RequireAuthorization(Permissions.VouchersView)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("سند صرف واحد مع أسطره (vouchers.view، ETag): يغذّي ورقة الطباعة")
            .WithDescription("id, no, orderId, orderNo, date, status, note, issuedBy, issuedAt, cancelledAt, lines[{itemId,itemName,unit,cost,qty,value}], qty, value, createdAt, version.");
}
