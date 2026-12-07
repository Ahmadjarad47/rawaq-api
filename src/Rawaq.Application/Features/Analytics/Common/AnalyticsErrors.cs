using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Analytics.Common;

/// <summary>Part 10 errors (spec 10 section 4).</summary>
internal static class AnalyticsErrors
{
    /// <summary>R1.</summary>
    public static readonly Error InvalidBody = Error.Validation("Analytics.InvalidBody", "جسم الزيارة غير صالح: أرسل JSON بحجم أقل من 2 كيلوبايت.");

    /// <summary>R2.</summary>
    public static readonly Error InvalidHit = Error.Validation("Analytics.InvalidHit", "قيم الزيارة غير صالحة (sessionId أو page أو source أو device أو step أو region).");
}
