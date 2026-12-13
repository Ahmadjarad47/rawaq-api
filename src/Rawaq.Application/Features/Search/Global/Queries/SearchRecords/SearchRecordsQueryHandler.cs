using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Search.Global.Queries.SearchRecords;

/// <summary>
/// R1-R3 checks the request; R4 keeps the sources the caller holds the view key of (the cached access, not the token); each source runs once with
/// <c>limit + 1</c> (R8: <c>more</c>), the empty groups are dropped, and the groups with an exact hit move first, the rest stay in their fixed order (R9).
/// No cache and no audit (R12): the result is live.
/// </summary>
internal sealed class SearchRecordsQueryHandler(IEnumerable<ISearchSource> sources, IUserContext user, IAccessService access, IClock clock)
    : IQueryHandler<SearchRecordsQuery, SearchResult>
{
    public async ValueTask<Result<SearchResult>> Handle(SearchRecordsQuery query, CancellationToken cancellationToken)
    {
        var all = sources.OrderBy(s => s.Order).ToList();
        var q = query.Q?.Trim() ?? string.Empty;
        var limit = query.Limit ?? SearchLimits.DefaultLimit;
        var types = (query.Types ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);

        var failed = new List<string>();
        if (q.Length is < SearchLimits.MinLength or > SearchLimits.MaxLength)
        {
            failed.Add("q");
        }

        if (limit is < 1 or > SearchLimits.MaxLimit)
        {
            failed.Add("limit");
        }

        if (types.Any(t => all.All(s => s.Type != t)))
        {
            failed.Add("types");
        }

        if (failed.Count > 0)
        {
            return SearchErrors.Invalid(failed);
        }

        var granted = user.UserId is { } userId ? await access.GetAsync(userId, cancellationToken) : null;
        var allowed = all.Where(s => granted?.Has(s.Permission) == true && (types.Count == 0 || types.Contains(s.Type))).ToList();

        var terms = SearchTerms.Create(q, clock.Today);
        var groups = new List<SearchGroup>();
        foreach (var source in allowed)
        {
            var hits = await source.FindAsync(terms, limit + 1, cancellationToken);
            if (hits.Count > 0)
            {
                groups.Add(new SearchGroup(source.Type, hits.Count > limit, [.. hits.Take(limit)]));
            }
        }

        // OrderBy is stable: inside "has an exact hit" and "has none" the fixed order stays.
        var ordered = groups.OrderBy(g => g.Hits[0].Match == SearchMatch.Exact ? 0 : 1).ToList();
        return new SearchResult(q, ordered);
    }
}
