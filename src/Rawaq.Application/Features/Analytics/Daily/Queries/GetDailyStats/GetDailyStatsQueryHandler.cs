using System.Globalization;
using System.Text.Json;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Analytics.Daily.Common;
using Rawaq.Domain.Analytics;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Analytics.Daily.Queries.GetDailyStats;

/// <summary>One range read on the primary key of <c>daily_stats</c>; the JSON columns are completed with a zero for every key of the contract.</summary>
internal sealed class GetDailyStatsQueryHandler(IRawSql sql) : IQueryHandler<GetDailyStatsQuery, IReadOnlyList<DailyStatsResponse>>
{
    private const string Statement = """
        SELECT day, views, sessions, uniques, bounce_rate, avg_session_sec,
               pages::text AS pages, sources::text AS sources, devices::text AS devices, regions::text AS regions, funnel::text AS funnel,
               array_to_string(hourly_views, ',') AS hourly_views, array_to_string(hourly_sessions, ',') AS hourly_sessions
        FROM analytics.daily_stats
        WHERE day >= {0}::date AND day <= {1}::date
        ORDER BY day
        """;

    public async ValueTask<Result<IReadOnlyList<DailyStatsResponse>>> Handle(GetDailyStatsQuery query, CancellationToken cancellationToken)
    {
        var rows = await sql.QueryAsync<DailyStatsRow>(Statement, [query.From, query.To], cancellationToken);
        return Result.Success<IReadOnlyList<DailyStatsResponse>>([.. rows.Select(Map)]);
    }

    private static DailyStatsResponse Map(DailyStatsRow row) => new(
        row.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        row.Views,
        row.Sessions,
        row.Uniques,
        row.BounceRate,
        row.AvgSessionSec,
        Counts(row.Pages, AnalyticsKeys.Pages),
        Counts(row.Sources, AnalyticsKeys.Sources),
        Counts(row.Devices, AnalyticsKeys.Devices),
        Counts(row.Regions, AnalyticsKeys.Regions),
        Counts(row.Funnel, AnalyticsKeys.Funnel),
        Hours(row.HourlyViews),
        Hours(row.HourlySessions));

    private static Dictionary<string, int> Counts(string json, IReadOnlyList<string> keys)
    {
        var result = keys.ToDictionary(k => k, _ => 0);
        using var document = JsonDocument.Parse(json);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (result.ContainsKey(property.Name))
            {
                result[property.Name] = property.Value.GetInt32();
            }
        }

        return result;
    }

    private static int[] Hours(string text)
    {
        var hours = new int[24];
        var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < Math.Min(24, parts.Length); i++)
        {
            hours[i] = int.Parse(parts[i], CultureInfo.InvariantCulture);
        }

        return hours;
    }
}
