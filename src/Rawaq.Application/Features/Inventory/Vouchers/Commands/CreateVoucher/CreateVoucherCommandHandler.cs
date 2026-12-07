using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.CreateVoucher;

internal sealed class CreateVoucherCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    INumberAllocator numbers,
    VoucherIssuer issuer,
    UserGuards guards) : ICommandHandler<CreateVoucherCommand, VoucherResponse>
{
    public const string NumberScope = "voucher";

    public async ValueTask<Result<VoucherResponse>> Handle(CreateVoucherCommand command, CancellationToken cancellationToken)
    {
        var draft = command.ToDraft();
        if (Voucher.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        // Save and issue is one step: it needs the right to issue on top of the right to create.
        if (command.IssueNow && !await guards.HasPermissionAsync(Permissions.VouchersEdit, cancellationToken))
        {
            return Error.Forbidden("Auth.Forbidden", "ليست لديك صلاحية تنفيذ هذا الإجراء.");
        }

        if (await db.EnsureOrderAsync(draft.OrderId, null, cancellationToken) is { IsFailure: true } order)
        {
            return order.Error;
        }

        if (await db.EnsureItemsAsync(draft.Lines.Select(l => l.ItemId), new HashSet<Guid>(), cancellationToken) is { IsFailure: true } items)
        {
            return items.Error;
        }

        var no = Voucher.FormatNo(await numbers.NextAsync(NumberScope, 0, cancellationToken));
        var created = Voucher.Create(no, draft);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var voucher = created.Value;
        db.Vouchers.Add(voucher);
        if (command.IssueNow && await issuer.IssueAsync(voucher, command.IssuedBy, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VoucherReader.LoadAsync(db, voucher.Id, cancellationToken) ?? throw new InvalidOperationException("The voucher that was just saved is missing.");
    }
}
