using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Common;

/// <summary>Part 09 errors (spec 09 section 4).</summary>
internal static class InsightsErrors
{
    /// <summary>R9.</summary>
    public static readonly Error InvalidPeriod = Error.Validation("Insights.InvalidPeriod", "الفترة غير معروفة. القيم الممكنة: month وd30 وyear وall.");
}
