using FluentValidation;

namespace Rawaq.Application.Features.Assistant.Usage.Queries.GetAssistantUsage;

internal sealed class GetAssistantUsageQueryValidator : AbstractValidator<GetAssistantUsageQuery>
{
    public GetAssistantUsageQueryValidator() =>
        RuleFor(q => q.To)
            .Must((q, to) => q.From is null || to is null || (q.From <= to && to.Value.DayNumber - q.From.Value.DayNumber < GetAssistantUsageQuery.MaxDays))
            .WithMessage("from قبل to، والمدى حتى 366 يوماً.")
            .OverridePropertyName("to");
}
