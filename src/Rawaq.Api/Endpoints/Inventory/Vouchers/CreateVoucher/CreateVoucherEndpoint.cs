using Mediator;
using Rawaq.Api.Endpoints.Inventory.Vouchers.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Commands.CreateVoucher;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.CreateVoucher;

internal sealed class CreateVoucherEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("vouchers", async (VoucherRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateVoucherCommand(r.OrderId, r.Date, r.Note, r.Lines, r.IssueNow ?? false, r.IssuedBy), ct))
                    .ToCreatedETagResult(response, v => v.Version, v => "/api/v1/vouchers/" + v.Id))
            .RequireAuthorization(Permissions.VouchersCreate)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("إنشاء سند صرف مسودة (vouchers.create): الرقم ISS-NNNN، الأسطر المكررة تُدمَج. issueNow=true يحفظ ويصرف ذرّياً (ويحتاج vouchers.edit)")
            .WithDescription("الطلب (إن وُجد) pending أو in-progress (422 Voucher.OrderNotFound / OrderNotActive)، الأصناف موجودة وفعّالة (422 StockItem.Inactive). issueNow مع عجز ← 422 Voucher.Shortage مع shortages ولا يُحفظ شيء ولا يُستهلك رقم.");
}
