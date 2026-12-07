using Mediator;
using Rawaq.Api.Endpoints.Inventory.Vouchers.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Commands.IssueVoucher;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.IssueVoucher;

internal sealed class IssueVoucherEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("vouchers/{id:guid}/issue", async (Guid id, IssueVoucherRequest? r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new IssueVoucherCommand(id, r?.IssuedBy, version), ct)).ToETagResult(http.Response, v => v.Version))
            .RequireAuthorization(Permissions.VouchersEdit)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("صرف سند مسودة (vouchers.edit، If-Match): حركة out لكل سطر. issuedBy اختياري (اسم المستخدم افتراضياً)")
            .WithDescription("أي عجز ← 422 Voucher.Shortage مع shortages[{itemId,itemName,need,have,short}] ولا حركة ولا تغيّر حالة. غير المسودة 409 Voucher.NotDraft، الصنف المعطّل 422 StockItem.Inactive. نشاط stock وأحداث vouchers وstock وstock-moves.");
}
