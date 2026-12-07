using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>
/// R12, shared by the issue command and the create-and-issue: locks the voucher's items in id order, refuses the whole voucher when any line is short (nothing is posted), otherwise posts
/// one <c>out</c> move per line (ref = the voucher number, note = the order number), marks the voucher issued and adds the <c>stock</c> activity line. Nothing is saved: the caller is a
/// transactional command and saves once.
/// </summary>
internal sealed class VoucherIssuer(IApplicationDbContext db, StockLedger ledger, IActivityLog activity, IUserContext user, IClock clock)
{
    public async Task<Result> IssueAsync(Voucher voucher, string? issuedBy, CancellationToken cancellationToken)
    {
        var items = await ledger.LockAndLoadAsync(voucher.Lines.Select(l => l.ItemId), cancellationToken);
        if (voucher.Lines.Any(l => !items.ContainsKey(l.ItemId)))
        {
            return VoucherErrors.ItemNotFound;
        }

        if (voucher.Lines.Any(l => !items[l.ItemId].Active))
        {
            return StockItemErrors.Inactive;
        }

        var shortages = voucher.Shortages(items);
        if (shortages.Count > 0)
        {
            return VoucherErrors.Shortage(shortages);
        }

        var orderNo = voucher.OrderId is { } orderId
            ? await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => o.No).FirstOrDefaultAsync(cancellationToken)
            : null;

        // The date of the move is today (the front end posts the issue moves on the day it issues).
        foreach (var line in voucher.Lines.OrderBy(l => l.LineNo))
        {
            var posted = ledger.Post(items[line.ItemId], StockMoveKind.Out, line.Qty, clock.Today, voucher.No, orderNo, StockMoveSource.VoucherIssue, voucher.Id, clamp: false);
            if (posted.IsFailure)
            {
                return posted;
            }
        }

        if (voucher.Issue(string.IsNullOrWhiteSpace(issuedBy) ? user.UserName : issuedBy, clock.UtcNow) is { IsFailure: true } failed)
        {
            return failed;
        }

        activity.Write(ActivityKind.Stock, ActivityTexts.VoucherIssued(voucher.No, orderNo), new ActivitySubject("vouchers", voucher.Id, voucher.No));
        return Result.Success();
    }
}
