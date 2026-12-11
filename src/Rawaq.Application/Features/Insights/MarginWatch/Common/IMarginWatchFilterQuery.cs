namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>A query that carries the margin watch filter (the list and the export), so one validator serves both.</summary>
public interface IMarginWatchFilterQuery
{
    MarginWatchFilter Filter { get; }
}
