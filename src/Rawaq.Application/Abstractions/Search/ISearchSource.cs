namespace Rawaq.Application.Abstractions.Search;

/// <summary>
/// One group of the global search (spec 14 section 2.3). Every part registers its own sources (multiple registrations, scoped); the search runs the
/// ones the caller may view, one after the other on the request's connection, and asks each for <c>take</c> hits at most, best first.
/// </summary>
public interface ISearchSource
{
    /// <summary>The group name in the response (kebab-case, plural), also the value of <c>types=</c>: <c>orders</c>.</summary>
    string Type { get; }

    /// <summary>The view key that shows the group: <c>orders.view</c>.</summary>
    string Permission { get; }

    /// <summary>The fixed place of the group (R9), lower first.</summary>
    int Order { get; }

    Task<IReadOnlyList<SearchHit>> FindAsync(SearchTerms terms, int take, CancellationToken cancellationToken);
}
