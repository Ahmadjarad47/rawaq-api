using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.UpdateVoucher;

/// <summary>R11: replaces the order, the date, the note and the lines of a draft voucher (If-Match). An issued or cancelled one is <c>Voucher.NotDraft</c>.</summary>
public sealed record UpdateVoucherCommand(Guid Id, Guid? OrderId, DateOnly? Date, string? Note, IReadOnlyList<VoucherLineInput>? Lines, uint ExpectedVersion)
    : ICommand<VoucherResponse>, ITransactionalCommand, IVoucherDraftCommand;
