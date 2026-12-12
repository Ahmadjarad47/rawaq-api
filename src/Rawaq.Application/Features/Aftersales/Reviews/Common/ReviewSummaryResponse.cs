namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>
/// The summary of the reviews in a period (R14, staff only). <c>Count</c> and <c>Average</c>: the submitted reviews (any moderation status) whose submission day is in the period; <c>Distribution</c>: how many
/// have 1, 2, 3, 4, 5 stars; <c>ResponseRate</c>: of the reviews whose request was sent in the period, the share that was submitted (0 to 1, three decimals).
/// </summary>
public sealed record ReviewSummaryResponse(int Count, decimal? Average, IReadOnlyList<int> Distribution, decimal ResponseRate, IReadOnlyList<ReviewTeamSummary> ByTeam);
