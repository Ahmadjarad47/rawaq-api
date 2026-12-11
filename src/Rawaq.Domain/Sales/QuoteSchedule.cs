namespace Rawaq.Domain.Sales;

/// <summary>
/// The validity and the first follow-up day of a new quote (spec 22 R1): both counted from the Kuwait day of the creation, by the days of the settings.
/// </summary>
public sealed record QuoteSchedule(DateOnly ValidUntil, DateOnly? FollowUpAt)
{
    public const int DefaultValidDays = 14;
    public const int DefaultFollowUpDays = 2;

    /// <summary>R1: <c>today + validDays</c> and <c>today + followUpDays</c>.</summary>
    public static QuoteSchedule For(DateOnly today, int validDays, int followUpDays) => new(today.AddDays(validDays), today.AddDays(followUpDays));

    /// <summary>The settings defaults (14 and 2 days) from the Kuwait day (+03:00) of <paramref name="now"/>.</summary>
    public static QuoteSchedule Default(DateTimeOffset now) =>
        For(DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(3)).DateTime), DefaultValidDays, DefaultFollowUpDays);
}
