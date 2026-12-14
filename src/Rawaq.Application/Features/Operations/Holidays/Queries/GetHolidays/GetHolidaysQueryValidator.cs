using FluentValidation;

namespace Rawaq.Application.Features.Operations.Holidays.Queries.GetHolidays;

internal sealed class GetHolidaysQueryValidator : AbstractValidator<GetHolidaysQuery>
{
    public GetHolidaysQueryValidator() =>
        RuleFor(q => q)
            .Must(q => q.From <= q.To && q.To.DayNumber - q.From.DayNumber < GetHolidaysQuery.MaxDays).WithMessage("from لا يتجاوز to والفترة حتى 400 يوم.")
            .OverridePropertyName("to");
}
