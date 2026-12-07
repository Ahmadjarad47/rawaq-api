using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.Vouchers.Commands.DeleteVoucher;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.Vouchers.DeleteVoucher;

internal sealed class DeleteVoucherEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("vouchers/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteVoucherCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.VouchersDelete)
            .WithTags(InventoryTags.Vouchers)
            .WithSummary("حذف مسودة سند (vouchers.delete، If-Match)")
            .WithDescription("المصروف أو الملغى ← 409 Voucher.NotDraft.");
}
