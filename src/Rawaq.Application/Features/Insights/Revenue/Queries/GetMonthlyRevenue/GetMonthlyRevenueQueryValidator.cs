using System.Text.RegularExpressions;
using FluentValidation;

namespace Rawaq.Application.Features.Insights.Revenue.Queries.GetMonthlyRevenue;

internal sealed partial class GetMonthlyRevenueQueryValidator : AbstractValidator<GetMonthlyRevenueQuery>
{
    public GetMonthlyRevenueQueryValidator()
    {
        RuleFor(q => q.Months)
            .Must(v => v is null or (>= 1 and <= GetMonthlyRevenueQuery.MaxMonths)).WithMessage("عدد الأشهر من 1 إلى 36.")
            .OverridePropertyName("months");
        RuleFor(q => q.End)
            .Must(v => v is null || MonthPattern().IsMatch(v)).WithMessage("الشهر الأخير بصيغة YYYY-MM.")
            .OverridePropertyName("end");
    }

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex MonthPattern();
}
