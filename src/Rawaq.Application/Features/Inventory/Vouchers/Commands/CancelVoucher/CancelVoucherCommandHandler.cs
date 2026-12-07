using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.CancelVoucher;

internal sealed class CancelVoucherCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    StockLedger ledger,
    IActivityLog activity,
    IClock clock,
    UserGuards guards) : ICommandHandler<CancelVoucherCommand, VoucherResponse>
{
    public const string CancelNote = "cancel";

    public async ValueTask<Result<VoucherResponse>> Handle(CancelVoucherCommand command, CancellationToken cancellationToken)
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

        if (voucher.Status == VoucherStatus.Cancelled)
        {
            return VoucherErrors.AlreadyCancelled;
        }

        // R13: giving the quantities back is an approval: the draft needs only the edit right the endpoint asked for.
        if (voucher.Status == VoucherStatus.Issued && !await guards.HasPermissionAsync(Permissions.VouchersApprove, cancellationToken))
        {
            return Error.Forbidden("Auth.Forbidden", "ليست لديك صلاحية تنفيذ هذا الإجراء.");
        }

        if (voucher.Cancel(clock.UtcNow, out var wasIssued) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        if (wasIssued)
        {
            // The items may have been stopped since the issue: the quantities still go back.
            var items = await ledger.LockAndLoadAsync(voucher.Lines.Select(l => l.ItemId), cancellationToken);
            foreach (var line in voucher.Lines.OrderBy(l => l.LineNo))
            {
                var posted = ledger.Post(items[line.ItemId], StockMoveKind.In, line.Qty, clock.Today, voucher.No, CancelNote, StockMoveSource.VoucherCancel, voucher.Id, clamp: false);
                if (posted.IsFailure)
                {
                    return posted.Error;
                }
            }
        }

        activity.Write(ActivityKind.Stock, ActivityTexts.VoucherCancelled(voucher.No, wasIssued), new ActivitySubject("vouchers", voucher.Id, voucher.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VoucherReader.LoadAsync(db, voucher.Id, cancellationToken) ?? throw new InvalidOperationException("The voucher that was just saved is missing.");
    }
}
