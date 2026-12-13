namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>R14: the filters of the margin watch list and its export: <c>Kind</c> (quote or order), <c>MaxMargin</c> (0 to 90, keeps the lines at or under it) and <c>Sort</c> (margin, impact or date).</summary>
public sealed record MarginWatchFilter(string? Kind, decimal? MaxMargin, string? Sort);
