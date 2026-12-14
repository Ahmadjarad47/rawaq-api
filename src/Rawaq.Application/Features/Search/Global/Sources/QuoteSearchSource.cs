using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Quotes (spec 14 section 4.2): the number, the normalised customer name and the phone digits, each on its own trigram index (<c>ix_quotes_no_trgm</c>,
/// <c>ix_quotes_name_trgm</c>, <c>ix_quotes_phone_trgm</c>) so PostgreSQL ORs three bitmap scans. Exact = the number or the quote's own phone.
/// </summary>
internal sealed class QuoteSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string NameKey = ArabicSearch.SqlTranslate("q.customer_name");

    public override string Type => "quotes";

    public override string Permission => Permissions.QuotesView;

    public override int Order => 20;

    protected override string HitType => "quote";

    protected override string Route(Guid id) => $"/admin/quotes?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var phoneMatch = terms.IsPhone ? $" OR q.phone_digits LIKE {args.Add(terms.PhoneContains)}" : string.Empty;
        var phoneExact = terms.IsPhone ? $" OR q.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        return $"""
            SELECT q.id AS id, q.no AS title, NULL::text AS title_en, concat_ws(' · ', q.customer_name, nullif(q.phone, '')) AS subtitle, q.status AS status,
                   CASE WHEN lower(q.no) = {args.Add(terms.Lower)}{phoneExact} THEN 0
                        WHEN lower(q.no) LIKE {args.Add(terms.Prefix)} OR {NameKey} LIKE {args.Add(terms.NamePrefix)} THEN 1
                        ELSE 2 END AS rank
            FROM sales.quotes q
            WHERE lower(q.no) LIKE {args.Add(terms.Text)} OR {NameKey} LIKE {args.Add(terms.Name)}{phoneMatch}
            ORDER BY rank, q.created_at DESC, q.no DESC
            LIMIT {args.Add(take)}
            """;
    }
}
