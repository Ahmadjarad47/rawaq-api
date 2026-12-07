using FluentValidation;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// R2 and the limits of R4 for a create and an edit, one Arabic message per field (<c>customerId</c>, <c>site</c>, <c>dueDate</c>, <c>notes</c>,
/// <c>items</c>, <c>items[0].qty</c>...). The quantity is a number here so 1.5 is a field error, not a malformed body.
/// </summary>
internal abstract class OrderDraftValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IOrderDraftCommand
{
    protected OrderDraftValidator()
    {
        RuleFor(c => c.CustomerId).NotEmpty().WithMessage("العميل مطلوب.");
        RuleFor(c => c.Site).Must(v => v?.Trim().Length is > 0 and <= Order.SiteMaxLength).WithMessage("الموقع مطلوب (حتى 150 حرفاً).");
        RuleFor(c => c.DueDate).NotNull().WithMessage("تاريخ التسليم مطلوب.");
        RuleFor(c => c.Notes).Must(v => (v?.Trim().Length ?? 0) <= CrmRules.NotesMaxLength).WithMessage("الملاحظات يجب ألا تتجاوز 2000 حرف.");
        RuleFor(c => c.Items).Must(v => v is { Count: >= 1 and <= Order.MaxItems }).WithMessage("أضف بنداً واحداً على الأقل (حتى 100 بند).");
        RuleForEach(c => c.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).NotEmpty().WithMessage("المنتج مطلوب.");
            item.RuleFor(i => i.Qty)
                .Must(v => v is >= Order.MinQty and <= Order.MaxQty && decimal.Truncate(v) == v).WithMessage("الكمية عدد صحيح من 1 إلى 10000.");
            item.RuleFor(i => i.UnitPrice)
                .Must(v => v is >= 0 and <= Order.MaxUnitPrice && decimal.Round(v, 3) == v).WithMessage("سعر الوحدة صفر أو أكثر بثلاث خانات عشرية كحد أقصى.");
            item.RuleFor(i => i.Width).Must(v => v is null or (>= 1 and <= Order.MaxSize)).WithMessage("العرض من 1 إلى 1000 سم.");
            item.RuleFor(i => i.Height).Must(v => v is null or (>= 1 and <= Order.MaxSize)).WithMessage("الارتفاع من 1 إلى 1000 سم.");
        });
    }
}
