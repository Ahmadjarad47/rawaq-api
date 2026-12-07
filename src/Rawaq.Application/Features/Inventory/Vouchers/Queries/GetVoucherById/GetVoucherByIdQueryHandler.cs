using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVoucherById;

internal sealed class GetVoucherByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetVoucherByIdQuery, VoucherResponse>
{
    public async ValueTask<Result<VoucherResponse>> Handle(GetVoucherByIdQuery query, CancellationToken cancellationToken)
    {
        var voucher = await VoucherReader.LoadAsync(db, query.Id, cancellationToken);
        return voucher is null ? VoucherErrors.NotFound : voucher;
    }
}
