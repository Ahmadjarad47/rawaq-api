using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Common;

/// <summary>Part 09 errors (spec 09 section 4).</summary>
internal static class InsightsErrors
{
    /// <summary>R9.</summary>
    public static readonly Error InvalidPeriod = Error.Validation("Insights.InvalidPeriod", "الفترة غير معروفة. القيم الممكنة: month وd30 وyear وall.");

    /// <summary>Spec 11 R9: <c>from</c> after <c>to</c>, a period longer than two years, or only one of the two given.</summary>
    public static readonly Error InvalidRange = Error.Validation("Insights.InvalidRange", "الفترة غير صالحة: لازم from وto سوا، from قبل to أو مساوٍ له، والمدى حتى 731 يوماً.");

    public static readonly Error InvalidGroupBy = Error.Validation("Insights.InvalidGroupBy", "التجميع غير معروف. القيم الممكنة: day وweek وmonth وdoor-type وproduct وcustomer.");

    public static readonly Error DailyRangeTooLong = Error.Validation("Insights.DailyRangeTooLong", "التجميع اليومي حتى 92 يوماً؛ استعمل week أو month لفترة أطول.");
}
