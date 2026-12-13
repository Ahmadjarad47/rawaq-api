using FluentValidation;

namespace Rawaq.Application.Features.Operations.Calendar.Queries.GetCalendar;

internal sealed class GetCalendarQueryValidator : AbstractValidator<GetCalendarQuery>
{
    public GetCalendarQueryValidator()
    {
        RuleFor(q => q.Kind)
            .Must(v => string.IsNullOrEmpty(v) || GetCalendarQuery.Kinds.Contains(v)).WithMessage("النوع: delivery أو installation أو service.")
            .OverridePropertyName("kind");
        RuleFor(q => q.Status)
            .Must(v => string.IsNullOrEmpty(v) || GetCalendarQuery.Statuses.Contains(v)).WithMessage("الحالة: planned أو on-the-way أو done أو failed.")
            .OverridePropertyName("status");
    }
}
