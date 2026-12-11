using FluentValidation;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuotes;

internal sealed class GetQuotesQueryValidator : AbstractValidator<GetQuotesQuery>
{
    public GetQuotesQueryValidator()
    {
        RuleFor(q => q.Filter.Status)
            .Must(v => string.IsNullOrEmpty(v) || QuoteFilter.Statuses.Contains(v)).WithMessage("الحالة: new أو contacted أو converted أو lost أو all.");
        RuleFor(q => q.Filter.Source)
            .Must(v => string.IsNullOrEmpty(v) || QuoteFilter.Sources.Contains(v)).WithMessage("المصدر: configurator أو contact أو survey.");
        RuleFor(q => q.Filter.Sort)
            .Must(v => string.IsNullOrEmpty(v) || QuoteFilter.SortFields.Contains(v)).WithMessage("الفرز: newest أو total أو eta.");
        RuleFor(q => q.Filter.FollowUp)
            .Must(v => string.IsNullOrEmpty(v) || QuoteFilter.FollowUps.Contains(v)).WithMessage("المتابعة: due أو expiring أو expired أو none.");
        RuleFor(q => q.Filter)
            .Must(f => f.From is null || f.To is null || f.From <= f.To).WithMessage("تاريخ البداية يجب ألا يتجاوز تاريخ النهاية.");
    }
}
