using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.IssueVoucher;

/// <summary>
/// R12: issues a draft voucher (If-Match). The items are locked in id order; any shortage refuses the whole voucher (<c>Voucher.Shortage</c> with <c>shortages</c>, nothing posted), otherwise one
/// <c>out</c> move per line is posted and the voucher is issued by <c>IssuedBy</c> (the signed-in user's name by default).
/// </summary>
public sealed record IssueVoucherCommand(Guid Id, string? IssuedBy, uint ExpectedVersion) : ICommand<VoucherResponse>, ITransactionalCommand;
