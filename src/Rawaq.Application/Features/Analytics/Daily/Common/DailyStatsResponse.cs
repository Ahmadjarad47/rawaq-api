namespace Rawaq.Application.Features.Analytics.Daily.Common;

/// <summary>One day of the nightly rollup. Every key of <c>pages</c>, <c>sources</c>, <c>devices</c>, <c>regions</c> and <c>funnel</c> is present (zero when unseen), as in the live snapshot.</summary>
public sealed record DailyStatsResponse(
    string Day,
    int Views,
    int Sessions,
    int Uniques,
    decimal BounceRate,
    int AvgSessionSec,
    IReadOnlyDictionary<string, int> Pages,
    IReadOnlyDictionary<string, int> Sources,
    IReadOnlyDictionary<string, int> Devices,
    IReadOnlyDictionary<string, int> Regions,
    IReadOnlyDictionary<string, int> Funnel,
    IReadOnlyList<int> HourlyViews,
    IReadOnlyList<int> HourlySessions);
