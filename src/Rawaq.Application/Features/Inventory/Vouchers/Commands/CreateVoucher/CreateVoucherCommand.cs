using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.CreateVoucher;

/// <summary>
/// R9 to R12: a new draft voucher numbered <c>ISS-NNNN</c> from the counter, with the merged lines. The linked order, if any, must be pending or in progress (R10); each item exists and is active (R5).
/// <c>IssueNow</c> saves and issues in one atomic step (it also needs <c>vouchers.edit</c>): a shortage refuses everything, so no voucher is saved and no number is used.
/// </summary>
public sealed record CreateVoucherCommand(Guid? OrderId, DateOnly? Date, string? Note, IReadOnlyList<VoucherLineInput>? Lines, bool IssueNow, string? IssuedBy)
    : ICommand<VoucherResponse>, ITransactionalCommand, IVoucherDraftCommand;
