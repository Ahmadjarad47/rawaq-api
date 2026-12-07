using FluentValidation;

namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The query-string rules of the stock list and the export (one Arabic message per parameter, keyed by the parameter name).</summary>
internal abstract class StockFilterValidator<TQuery> : AbstractValidator<TQuery>
    where TQuery : IStockFilterQuery
{
    protected StockFilterValidator()
    {
        RuleFor(q => q.Filter.Level)
            .Must(v => string.IsNullOrEmpty(v) || StockFilter.Levels.Contains(v)).WithMessage("المستوى: ok أو low أو out.")
            .OverridePropertyName("level");
        RuleFor(q => q.Filter.Sort)
            .Must(v => string.IsNullOrEmpty(v) || StockFilter.SortFields.Contains(v)).WithMessage("الفرز: name أو qty أو value (و - في البداية للتنازلي).")
            .OverridePropertyName("sort");
    }
}
