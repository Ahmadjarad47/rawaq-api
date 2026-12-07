using FluentValidation;

namespace Rawaq.Application.Features.Insights.Sales.Queries.GetSales;

internal sealed class GetSalesQueryValidator : AbstractValidator<GetSalesQuery>
{
    public GetSalesQueryValidator() =>
        RuleFor(q => q.Limit)
            .Must(v => v is null or (>= 1 and <= GetSalesQuery.MaxLimit)).WithMessage("عدد الصفوف من 1 إلى 50.")
            .OverridePropertyName("limit");
}
