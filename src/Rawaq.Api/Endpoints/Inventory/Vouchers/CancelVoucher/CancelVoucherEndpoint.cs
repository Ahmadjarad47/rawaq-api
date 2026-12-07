using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Commands.CancelVoucher;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.CancelVoucher;

internal sealed class CancelVoucherEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("vouchers/{id:guid}/cancel", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new CancelVoucherCommand(id, version), ct)).ToETagResult(http.Response, v => v.Version))
            .RequireAuthorization(Permissions.VouchersEdit)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("إلغاء سند (vouchers.edit للمسودة، وvouchers.approve للمصروف، If-Match): المصروف يعيد الكميات بحركات in معاكسة")
            .WithDescription("مصروف بدون vouchers.approve ← 403 Auth.Forbidden، الملغى ← 409 Voucher.AlreadyCancelled. نشاط stock.");
}
