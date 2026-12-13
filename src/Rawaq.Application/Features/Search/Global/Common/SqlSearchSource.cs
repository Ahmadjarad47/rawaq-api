using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;

namespace Rawaq.Application.Features.Search.Global.Common;

/// <summary>
/// A search group that is one SQL statement (spec 14 section 6): the statement filters with the same expressions as the trigram indexes, ranks
/// every row (0 exact, 1 prefix, 2 contains), sorts by the rank then the group's own order, and stops at <c>take</c>.
/// </summary>
internal abstract class SqlSearchSource(IRawSql sql) : ISearchSource
{
    public abstract string Type { get; }

    public abstract string Permission { get; }

    public abstract int Order { get; }

    /// <summary>The singular record type of the hits: <c>order</c>.</summary>
    protected abstract string HitType { get; }

    /// <summary>The statement; values only through <paramref name="args"/>. <paramref name="take"/> is the LIMIT.</summary>
    protected abstract string Statement(SearchTerms terms, SearchSql args, int take);

    /// <summary>The admin route that opens a record (spec 14 section 4.1).</summary>
    protected abstract string Route(Guid id);

    public async Task<IReadOnlyList<SearchHit>> FindAsync(SearchTerms terms, int take, CancellationToken cancellationToken)
    {
        var args = new SearchSql();
        var statement = Statement(terms, args, take);
        var rows = await sql.QueryAsync<SearchRow>(statement, args.Args, cancellationToken);
        return [.. rows.Select(r => new SearchHit(HitType, r.Id, r.Title, r.TitleEn, r.Subtitle, r.Status, Route(r.Id), SearchMatch.Of(r.Rank)))];
    }
}
