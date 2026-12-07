using FluentValidation;

namespace Rawaq.Application.Features.Insights.Profit.Queries.GetProfit;

internal sealed class GetProfitQueryValidator : AbstractValidator<GetProfitQuery>
{
    public GetProfitQueryValidator() =>
        RuleFor(q => q.CustomerLimit)
            .Must(v => v is null or (>= 1 and <= GetProfitQuery.MaxCustomerLimit)).WithMessage("عدد العملاء من 1 إلى 50.")
            .OverridePropertyName("customerLimit");
}
