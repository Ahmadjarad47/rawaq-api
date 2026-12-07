using FluentValidation;

namespace Rawaq.Application.Features.Analytics.Daily.Queries.GetDailyStats;

internal sealed class GetDailyStatsQueryValidator : AbstractValidator<GetDailyStatsQuery>
{
    public GetDailyStatsQueryValidator() =>
        RuleFor(q => q.To)
            .Must((q, to) => q.From <= to).WithMessage("تاريخ البداية بعد تاريخ النهاية.")
            .Must((q, to) => to.DayNumber - q.From.DayNumber < GetDailyStatsQuery.MaxDays).WithMessage("الفترة أطول من 400 يوم.")
            .OverridePropertyName("to");
}
