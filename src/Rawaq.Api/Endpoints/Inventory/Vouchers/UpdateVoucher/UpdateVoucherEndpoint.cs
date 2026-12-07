using Mediator;
using Rawaq.Api.Endpoints.Inventory.Vouchers.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Commands.UpdateVoucher;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.UpdateVoucher;

internal sealed class UpdateVoucherEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("vouchers/{id:guid}", async (Guid id, VoucherRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateVoucherCommand(id, r.OrderId, r.Date, r.Note, r.Lines, version), ct)).ToETagResult(http.Response, v => v.Version))
            .RequireAuthorization(Permissions.VouchersEdit)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("تعديل مسودة سند (vouchers.edit، If-Match): الطلب والتاريخ والملاحظة والأسطر")
            .WithDescription("المصروف أو الملغى ← 409 Voucher.NotDraft. الطلب لا يُفحص إلا إذا تغيّر (422 Voucher.OrderNotActive).");
}
