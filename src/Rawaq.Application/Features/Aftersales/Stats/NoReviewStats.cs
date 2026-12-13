using Rawaq.Application.Abstractions.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Stats;

/// <summary>The fallback until part 25 registers the real reader: no reviews for any team (part 24 then shows "—").</summary>
internal sealed class NoReviewStats : IReviewStats
{
    public Task<IReadOnlyList<TeamReviewStats>> ForTeamsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TeamReviewStats>>([]);
}
