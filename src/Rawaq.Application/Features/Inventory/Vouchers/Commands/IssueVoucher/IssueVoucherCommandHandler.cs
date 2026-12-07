using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.IssueVoucher;

internal sealed class IssueVoucherCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, VoucherIssuer issuer)
    : ICommandHandler<IssueVoucherCommand, VoucherResponse>
{
    public async ValueTask<Result<VoucherResponse>> Handle(IssueVoucherCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(VoucherLocks.For(command.Id), cancellationToken);
        var voucher = await db.Vouchers.Include(v => v.Lines).FirstOrDefaultAsync(v => v.Id == command.Id, cancellationToken);
        if (voucher is null)
        {
            return VoucherErrors.NotFound;
        }

        if (!voucher.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (voucher.Status != VoucherStatus.Draft)
        {
            return VoucherErrors.NotDraft;
        }

        if (await issuer.IssueAsync(voucher, command.IssuedBy, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VoucherReader.LoadAsync(db, voucher.Id, cancellationToken) ?? throw new InvalidOperationException("The voucher that was just saved is missing.");
    }
}
