using FluentValidation;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The query-string rules of the order list and the export (one Arabic message per parameter, keyed by the parameter name).</summary>
internal abstract class OrderFilterValidator<TQuery> : AbstractValidator<TQuery>
    where TQuery : IOrderFilterQuery
{
    protected OrderFilterValidator()
    {
        RuleFor(q => q.Filter.Status)
            .Must(v => string.IsNullOrEmpty(v) || OrderFilter.Statuses.Contains(v)).WithMessage("الحالة: all أو pending أو in-progress أو completed أو cancelled أو overdue.")
            .OverridePropertyName("status");
        RuleFor(q => q.Filter.Pay)
            .Must(v => string.IsNullOrEmpty(v) || OrderFilter.PayStates.Contains(v)).WithMessage("حالة الدفع: unpaid أو partial أو paid.")
            .OverridePropertyName("pay");
        RuleFor(q => q.Filter.Sort)
            .Must(v => string.IsNullOrEmpty(v) || OrderFilter.SortFields.Contains(v)).WithMessage("الفرز: newest أو due أو amount.")
            .OverridePropertyName("sort");
        RuleFor(q => q.Filter.Stage)
            .Must(v => v is null or (>= 0 and <= 5)).WithMessage("المرحلة من 0 إلى 5.")
            .OverridePropertyName("stage");
        RuleFor(q => q.Filter.DueWithinDays)
            .Must(v => v is null or (>= 0 and <= 365)).WithMessage("عدد الأيام من 0 إلى 365.")
            .OverridePropertyName("dueWithinDays");
        RuleFor(q => q.Filter)
            .Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.")
            .OverridePropertyName("from");
    }
}
