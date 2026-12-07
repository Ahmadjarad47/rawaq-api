using FluentValidation;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The input rules of a create and an edit, one Arabic message per field (<c>name</c>, <c>category</c>, <c>unit</c>, <c>minQty</c>, <c>cost</c>, <c>supplier</c>, <c>materialKey</c>).</summary>
internal abstract class StockItemDraftValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IStockItemDraftCommand
{
    protected StockItemDraftValidator()
    {
        RuleFor(c => c.Name).Must(v => v?.Trim().Length is > 0 and <= StockItem.NameMaxLength).WithMessage("اسم الصنف مطلوب (حتى 120 حرفاً).");
        RuleFor(c => c.Category).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("فئة الصنف مطلوبة.");
        RuleFor(c => c.Unit).Must(v => v?.Trim().Length is > 0 and <= StockItem.UnitMaxLength).WithMessage("وحدة القياس مطلوبة (حتى 20 حرفاً).");
        RuleFor(c => c.MinQty).NotNull().WithMessage("الحد الأدنى مطلوب.")
            .Must(v => v is not { } q || (q is >= 0 and <= StockItem.MaxQty && decimal.Round(q, 3) == q)).WithMessage("الحد الأدنى من 0 إلى 9,999,999.999 بثلاث خانات عشرية كحد أقصى.");
        RuleFor(c => c.Cost).NotNull().WithMessage("التكلفة مطلوبة.")
            .Must(v => v is not { } c || (c is >= 0 and <= StockItem.MaxCost && decimal.Round(c, 3) == c)).WithMessage("التكلفة من 0 إلى 999,999.999 بثلاث خانات عشرية كحد أقصى.");
        RuleFor(c => c.Supplier).Must(v => (v?.Trim().Length ?? 0) <= StockItem.SupplierMaxLength).WithMessage("اسم المورد يجب ألا يتجاوز 120 حرفاً.");
        RuleFor(c => c.MaterialKey).Must(v => string.IsNullOrWhiteSpace(v) || MaterialKeys.IsKnown(v.Trim())).WithMessage("مفتاح المادة غير معروف.");
        RuleFor(c => c.LeadDays).Must(v => v is null or (>= 0 and <= StockItem.MaxLeadDays)).WithMessage("مدة التوريد من 0 إلى 365 يوماً.");
    }
}
