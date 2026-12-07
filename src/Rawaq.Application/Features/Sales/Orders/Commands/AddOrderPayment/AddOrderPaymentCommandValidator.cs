using FluentValidation;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Commands.AddOrderPayment;

internal sealed class AddOrderPaymentCommandValidator : AbstractValidator<AddOrderPaymentCommand>
{
    public AddOrderPaymentCommandValidator()
    {
        RuleFor(c => c.Amount).Must(v => v is > 0).WithMessage("مبلغ الدفعة أكبر من صفر.");
        RuleFor(c => c.PaidOn).NotNull().WithMessage("تاريخ الدفعة مطلوب.");
        RuleFor(c => c.Method).NotNull().WithMessage("طريقة الدفع مطلوبة: cash أو knet أو transfer أو cheque.");
        RuleFor(c => c.Note).Must(v => (v?.Trim().Length ?? 0) <= OrderPayment.NoteMaxLength).WithMessage("ملاحظة الدفعة حتى 300 حرف.");
    }
}
