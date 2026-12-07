using FluentValidation;

namespace Rawaq.Application.Features.Operations.Production.Queries.GetProductionLoad;

internal sealed class GetProductionLoadQueryValidator : AbstractValidator<GetProductionLoadQuery>
{
    public GetProductionLoadQueryValidator() =>
        RuleFor(q => q.Days)
            .Must(v => v is null or (>= 1 and <= GetProductionLoadQuery.MaxDays)).WithMessage("عدد الأيام من 1 إلى 60.")
            .OverridePropertyName("days");
}
