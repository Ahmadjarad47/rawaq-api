using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Site surveys (spec 14 section 4.2): the number, the normalised name and address, and the phone. The view key is <c>quotes.view</c> like spec 21.
/// Exact = the number or the survey's own phone.
/// </summary>
internal sealed class SurveySearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string TextKey = ArabicSearch.SqlTranslate("s.contact_name || ' ' || s.address");
    private static readonly string NameKey = ArabicSearch.SqlTranslate("s.contact_name");

    public override string Type => "surveys";

    public override string Permission => Permissions.QuotesView;

    public override int Order => 40;

    protected override string HitType => "survey";

    protected override string Route(Guid id) => $"/admin/surveys/{id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var phoneMatch = terms.IsPhone ? $" OR s.phone_digits LIKE {args.Add(terms.PhoneContains)}" : string.Empty;
        var phoneExact = terms.IsPhone ? $" OR s.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        return $"""
            SELECT s.id AS id, s.no AS title, NULL::text AS title_en, concat_ws(' · ', s.contact_name, s.address) AS subtitle, s.status AS status,
                   CASE WHEN lower(s.no) = {args.Add(terms.Lower)}{phoneExact} THEN 0
                        WHEN lower(s.no) LIKE {args.Add(terms.Prefix)} OR {NameKey} LIKE {args.Add(terms.NamePrefix)} THEN 1
                        ELSE 2 END AS rank
            FROM operations.surveys s
            WHERE lower(s.no) LIKE {args.Add(terms.Text)} OR {TextKey} LIKE {args.Add(terms.Name)}{phoneMatch}
            ORDER BY rank, s.visit_date DESC, s.no DESC
            LIMIT {args.Add(take)}
            """;
    }
}
