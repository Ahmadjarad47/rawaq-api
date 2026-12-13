using Rawaq.Application.Abstractions.Aftersales;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>Stands in for the reviews of part 25 (which registers the real reader later): fixed rows for the teams it is given, whatever the period.</summary>
public sealed class FakeReviewStats(params TeamReviewStats[] rows) : IReviewStats
{
    public Task<IReadOnlyList<TeamReviewStats>> ForTeamsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TeamReviewStats>>(rows);
}
