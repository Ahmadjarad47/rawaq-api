namespace Rawaq.Application.Abstractions.Aftersales;

/// <summary>The reviews of one team in a period (spec 25, read by part 24).</summary>
public sealed record TeamReviewStats(Guid TeamId, int Count, decimal Average);
