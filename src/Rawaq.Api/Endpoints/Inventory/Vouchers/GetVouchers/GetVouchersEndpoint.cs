using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVouchers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.GetVouchers;

internal sealed class GetVouchersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("vouchers", async (string? status, Guid? orderId, string? q, DateOnly? from, DateOnly? to, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetVouchersQuery(status, orderId, q, from, to, page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.VouchersView)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("قائمة سندات الصرف (vouchers.view): status: draft|issued|cancelled، orderId، q (رقم السند أو الطلب)، from وto (تاريخ السند)، page وpageSize. الأحدث أولاً")
            .WithDescription("كل صف: id, no, orderId, orderNo, date, status, issuedBy, lineCount, qty, value (مجموع الكمية × التكلفة الحالية), version. مخزّنة 5 دقائق (البحث q لا يُخزَّن).");
}
