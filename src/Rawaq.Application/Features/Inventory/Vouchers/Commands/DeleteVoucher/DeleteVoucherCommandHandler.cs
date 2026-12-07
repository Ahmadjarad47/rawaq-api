using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.DeleteVoucher;

internal sealed class DeleteVoucherCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks) : ICommandHandler<DeleteVoucherCommand>
{
    public async ValueTask<Result> Handle(DeleteVoucherCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(VoucherLocks.For(command.Id), cancellationToken);
        var voucher = await db.Vouchers.FirstOrDefaultAsync(v => v.Id == command.Id, cancellationToken);
        if (voucher is null)
        {
            return VoucherErrors.NotFound;
        }

        if (!voucher.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (voucher.CanDelete() is { IsFailure: true } refused)
        {
            return refused;
        }

        db.Vouchers.Remove(voucher);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
