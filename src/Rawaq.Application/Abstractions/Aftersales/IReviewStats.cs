namespace Rawaq.Application.Abstractions.Aftersales;

/// <summary>What part 24 (team performance) reads from the reviews of part 25: one row per team that installed an order reviewed in the period.</summary>
public interface IReviewStats
{
    /// <summary>
    /// For the business days <paramref name="from"/> to <paramref name="to"/> (inclusive, Kuwait): <c>Count</c> = submitted reviews (Kuwait day of submission) on orders whose last done installation job
    /// was by that team, hidden ones included; <c>Average</c> = their mean rating rounded to two decimals. Teams with no review are left out.
    /// </summary>
    Task<IReadOnlyList<TeamReviewStats>> ForTeamsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
