using FluentValidation;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Commands.IssueVoucher;

internal sealed class IssueVoucherCommandValidator : AbstractValidator<IssueVoucherCommand>
{
    public IssueVoucherCommandValidator() =>
        RuleFor(c => c.IssuedBy).Must(v => (v?.Trim().Length ?? 0) <= Voucher.IssuedByMaxLength).WithMessage("اسم المصروف له يجب ألا يتجاوز 120 حرفاً.");
}
