using FluentValidation;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobs;

internal sealed class GetJobsQueryValidator : AbstractValidator<GetJobsQuery>
{
    public GetJobsQueryValidator()
    {
        RuleFor(q => q.Status)
            .Must(v => string.IsNullOrEmpty(v) || GetJobsQuery.Statuses.Contains(v)).WithMessage("الحالة: planned أو on-the-way أو done أو failed.")
            .OverridePropertyName("status");
        RuleFor(q => q)
            .Must(q => q.Week is null || (q.From is null && q.To is null)).WithMessage("استعمل week أو from وto، لا الاثنين معاً.")
            .OverridePropertyName("week");
        RuleFor(q => q)
            .Must(q => (q.From is null) == (q.To is null)).WithMessage("أرسل from وto معاً.")
            .OverridePropertyName("from");
        RuleFor(q => q)
            .Must(q => q.From is not { } from || q.To is not { } to || (from <= to && to.DayNumber - from.DayNumber < GetJobsQuery.MaxDays))
            .WithMessage("from لا يتجاوز to والفترة حتى 62 يوماً.")
            .OverridePropertyName("to");
    }
}
