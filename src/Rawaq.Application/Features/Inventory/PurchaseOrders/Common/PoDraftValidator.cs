using FluentValidation;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>The input rules of a create and an edit, one Arabic message per field (<c>supplier</c>, <c>date</c>, <c>expectedDate</c>, <c>notes</c>, <c>lines[0].qty</c>...).</summary>
internal abstract class PoDraftValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IPoDraftCommand
{
    protected PoDraftValidator()
    {
        RuleFor(c => c.Supplier).Must(v => (v?.Trim().Length ?? 0) <= PurchaseOrder.SupplierMaxLength).WithMessage("اسم المورد يجب ألا يتجاوز 120 حرفاً.");
        RuleFor(c => c.Date).NotNull().WithMessage("تاريخ الأمر مطلوب.");
        RuleFor(c => c.ExpectedDate).NotNull().WithMessage("تاريخ التوريد المتوقع مطلوب.");
        RuleFor(c => c)
            .Must(c => c.Date is null || c.ExpectedDate is null || c.ExpectedDate >= c.Date).WithMessage("تاريخ التوريد المتوقع لا يسبق تاريخ الأمر.")
            .OverridePropertyName("expectedDate");
        RuleFor(c => c.Notes).Must(v => (v?.Trim().Length ?? 0) <= PurchaseOrder.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 500 حرف.");
        RuleFor(c => c.Lines).NotNull().WithMessage("الأسطر مطلوبة (قد تكون فارغة في المسودة).");
        RuleForEach(c => c.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId).NotEmpty().WithMessage("الصنف مطلوب.");
            line.RuleFor(l => l.Qty).Must(v => v is > 0 and <= StockItem.MaxQty && decimal.Round(v, 3) == v).WithMessage("الكمية أكبر من صفر (حتى 3 خانات عشرية).");
            line.RuleFor(l => l.UnitCost)
                .Must(v => v is >= 0 and <= PurchaseOrder.MaxUnitCost && decimal.Round(v, 3) == v).WithMessage("تكلفة الوحدة صفر أو أكثر (حتى 3 خانات عشرية).");
        });
    }
}
