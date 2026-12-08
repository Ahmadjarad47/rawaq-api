using System.Text.Json;
using Rawaq.Application.Features.Analytics.Daily.Queries.GetDailyStats;
using Rawaq.Application.Features.Assistant.Tools.Common;
using P = Rawaq.Domain.Identity.Permissions;

namespace Rawaq.Application.Features.Assistant.Tools.GetSiteTraffic;

/// <summary>T16: website traffic of a period (<c>GetDailyStatsQuery</c>, part 10), summed.</summary>
internal sealed class GetSiteTrafficTool : AssistantTool
{
    public override string Name => "get_site_traffic";

    public override string Description =>
        "Public website traffic from..to (at most 400 days): total views, sessions, unique visitors, bounce rate and average session length, " +
        "views and sessions per day, and the top pages, traffic sources, devices and regions.";

    public override string Label => "عم إقرأ زيارات الموقع…";

    public override IReadOnlyList<string> Permissions => [P.DashboardView];

    public override JsonElement InputSchema { get; } = ToolSchema.Shape(
        ("from", ToolSchema.Date("First day, inclusive.")),
        ("to", ToolSchema.Date("Last day, inclusive.")));

    public override async Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken)
    {
        var read = new ToolInput(input);
        var range = read.Range(required: true, maxDays: GetDailyStatsQuery.MaxDays);
        if (!read.IsValid || range is not { } r)
        {
            return read.Failure;
        }

        var result = await AskAsync(context, new GetDailyStatsQuery(r.From, r.To), cancellationToken);
        if (result.IsFailure)
        {
            return ToolOutcome.FromError(result.Error);
        }

        var days = result.Value;
        var sessions = days.Sum(d => d.Sessions);
        return ToolOutcome.Data(new
        {
            from = r.From,
            to = r.To,
            totals = new
            {
                views = days.Sum(d => d.Views),
                sessions,
                uniques = days.Sum(d => d.Uniques),
                bounceRate = sessions == 0 ? 0 : Math.Round(days.Sum(d => d.BounceRate * d.Sessions) / sessions, 1),
                avgSessionSec = sessions == 0 ? 0 : days.Sum(d => d.AvgSessionSec * d.Sessions) / sessions,
            },
            byDay = days.Count <= 62 ? days.Select(d => new { d.Day, d.Views, d.Sessions }) : null,
            topPages = Top(days.Select(d => d.Pages)),
            topSources = Top(days.Select(d => d.Sources)),
            devices = Top(days.Select(d => d.Devices)),
            regions = Top(days.Select(d => d.Regions)),
        });
    }

    private static Dictionary<string, int> Top(IEnumerable<IReadOnlyDictionary<string, int>> maps) =>
        maps.SelectMany(m => m)
            .GroupBy(p => p.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, Count: g.Sum(p => p.Value)))
            .OrderByDescending(p => p.Count)
            .Take(10)
            .ToDictionary(p => p.Key, p => p.Count, StringComparer.Ordinal);
}
