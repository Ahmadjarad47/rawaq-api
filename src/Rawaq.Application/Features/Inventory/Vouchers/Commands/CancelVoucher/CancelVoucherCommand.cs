using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.CancelVoucher;

/// <summary>
/// R13: cancels a voucher (If-Match). A draft becomes cancelled with no moves (<c>vouchers.edit</c>). An issued one posts compensating <c>in</c> moves with the same quantities (source
/// <c>voucher-cancel</c>, note <c>cancel</c>) and needs <c>vouchers.approve</c>, checked inside the handler. A cancelled one is <c>Voucher.AlreadyCancelled</c>.
/// </summary>
public sealed record CancelVoucherCommand(Guid Id, uint ExpectedVersion) : ICommand<VoucherResponse>, ITransactionalCommand;
