using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.UpdateVoucher;

internal sealed class UpdateVoucherCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock, IUserContext user)
    : ICommandHandler<UpdateVoucherCommand, VoucherResponse>
{
    public async ValueTask<Result<VoucherResponse>> Handle(UpdateVoucherCommand command, CancellationToken cancellationToken)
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

        var draft = command.ToDraft();
        if (Voucher.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureOrderAsync(draft.OrderId, voucher.OrderId, cancellationToken) is { IsFailure: true } order)
        {
            return order.Error;
        }

        var existing = voucher.Lines.Select(l => l.ItemId).ToHashSet();
        if (await db.EnsureItemsAsync(draft.Lines.Select(l => l.ItemId), existing, cancellationToken) is { IsFailure: true } items)
        {
            return items.Error;
        }

        if (voucher.ApplyDraft(draft, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VoucherReader.LoadAsync(db, voucher.Id, cancellationToken) ?? throw new InvalidOperationException("The voucher that was just saved is missing.");
    }
}
