namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>R8: the mean customer rating (1 to 5, one decimal) of a team in the period and how many ratings it is made of.</summary>
public sealed record TeamRating(decimal Avg, int Count);
