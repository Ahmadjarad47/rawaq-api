using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>R2: the kind filter is <c>delivery</c>, <c>installation</c> or empty (all).</summary>
internal static class TeamPerformanceKinds
{
    public static bool IsKind(string? kind) => string.IsNullOrEmpty(kind) || Parse(kind) is not null;

    public static TeamKind? Parse(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "delivery" => TeamKind.Delivery,
        "installation" => TeamKind.Installation,
        _ => null,
    };
}
