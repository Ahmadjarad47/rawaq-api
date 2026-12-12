namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>The reviews of one installing team in the summary period.</summary>
public sealed record ReviewTeamSummary(Guid TeamId, string Name, int Count, decimal Average);
