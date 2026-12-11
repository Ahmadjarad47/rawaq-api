namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>R6 and R14: the lines under the limit, filtered and sorted (worst margin first by default; <c>impact</c> = the shortfall in dinars, biggest first; <c>date</c> = the newest document first).</summary>
internal static class MarginWatchView
{
    public static IReadOnlyList<MarginWatchRow> Apply(IReadOnlyList<MarginLine> lines, MarginWatchFilter filter)
    {
        var rows = lines.Where(l => l.Below).Select(l => l.Row);
        if (filter.Kind is not null)
        {
            rows = rows.Where(r => r.Kind == filter.Kind);
        }

        if (filter.MaxMargin is { } max)
        {
            rows = rows.Where(r => r.Margin <= max);
        }

        return [.. filter.Sort switch
        {
            MarginWatchKinds.SortImpact => rows.OrderByDescending(r => r.LossKwd).ThenBy(r => r.Margin).ThenBy(r => r.DocNo, StringComparer.Ordinal),
            MarginWatchKinds.SortDate => rows.OrderByDescending(r => r.DocAt).ThenBy(r => r.DocNo, StringComparer.Ordinal).ThenBy(r => r.LineNo),
            _ => rows.OrderBy(r => r.Margin).ThenByDescending(r => r.LossKwd).ThenBy(r => r.DocNo, StringComparer.Ordinal).ThenBy(r => r.LineNo),
        }];
    }
}
