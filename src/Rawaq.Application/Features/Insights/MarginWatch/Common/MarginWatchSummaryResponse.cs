namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>The dashboard card (spec 23 section 5): how many lines are under the limit (<c>Quotes</c> and <c>Orders</c> split it), how many watched lines have no cost at all (R5), the total shortfall and the worst line.</summary>
public sealed record MarginWatchSummaryResponse(
    int Below,
    int Quotes,
    int Orders,
    int Uncosted,
    decimal LossKwd,
    decimal MinMargin,
    MarginWorstResponse? Worst,
    DateTimeOffset? LastCostChangeAt);
