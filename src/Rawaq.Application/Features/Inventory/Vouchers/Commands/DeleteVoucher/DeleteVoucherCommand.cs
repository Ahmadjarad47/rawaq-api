using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.DeleteVoucher;

/// <summary>R11: deletes a draft voucher (If-Match) with its lines. An issued or cancelled one stays as the record of what happened (<c>Voucher.NotDraft</c>).</summary>
public sealed record DeleteVoucherCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
