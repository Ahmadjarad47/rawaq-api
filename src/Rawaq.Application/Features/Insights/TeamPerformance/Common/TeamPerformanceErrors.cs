using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>Part 24 errors (spec 24 section 4).</summary>
internal static class TeamPerformanceErrors
{
    /// <summary>R1: <c>from</c> after <c>to</c>, or a period longer than 366 days.</summary>
    public static readonly Error RangeInvalid = Error.Validation("Report.RangeInvalid", "الفترة غير صالحة: from قبل to أو مساوٍ له، وأطول فترة 366 يوماً.");
}
