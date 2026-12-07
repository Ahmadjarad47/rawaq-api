using FluentValidation;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Common;

/// <summary>R9 for a create and an edit, one Arabic message per field (<c>date</c>, <c>note</c>, <c>lines</c>, <c>lines[0].itemId</c>, <c>lines[0].qty</c>...).</summary>
internal abstract class VoucherDraftValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IVoucherDraftCommand
{
    protected VoucherDraftValidator()
    {
        RuleFor(c => c.Date).NotNull().WithMessage("تاريخ السند مطلوب.");
        RuleFor(c => c.Note).Must(v => (v?.Trim().Length ?? 0) <= Voucher.NoteMaxLength).WithMessage("الملاحظة يجب ألا تتجاوز 200 حرف.");
        RuleFor(c => c.Lines).Must(v => v is { Count: >= 1 }).WithMessage("أضف سطراً واحداً على الأقل للسند.");
        RuleForEach(c => c.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId).NotEmpty().WithMessage("الصنف مطلوب.");
            line.RuleFor(l => l.Qty)
                .Must(v => v is > 0 and <= StockItem.MaxQty && decimal.Round(v, 3) == v).WithMessage("الكمية أكبر من صفر (حتى 3 خانات عشرية).");
        });
    }
}
