using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>Contacts (spec 14 section 4.2): <c>name_search</c> and <c>phone_digits</c> (trigram indexed) and the normalised company. No status badge.</summary>
internal sealed class ContactSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string CompanyKey = ArabicSearch.SqlTranslate("coalesce(c.company, '')");

    public override string Type => "contacts";

    public override string Permission => Permissions.ContactsView;

    public override int Order => 80;

    protected override string HitType => "contact";

    protected override string Route(Guid id) => $"/admin/contacts?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var phoneMatch = terms.IsPhone ? $" OR c.phone_digits LIKE {args.Add(terms.PhoneContains)} OR c.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        var phoneExact = terms.IsPhone ? $" OR c.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        return $"""
            SELECT c.id AS id, c.name AS title, NULL::text AS title_en, concat_ws(' · ', c.role, c.company, nullif(c.phone, '')) AS subtitle, NULL::text AS status,
                   CASE WHEN c.name_search = {args.Add(terms.Normalized)}{phoneExact} THEN 0
                        WHEN c.name_search LIKE {args.Add(terms.NamePrefix)} THEN 1
                        ELSE 2 END AS rank
            FROM crm.contacts c
            WHERE c.name_search LIKE {args.Add(terms.Name)} OR {CompanyKey} LIKE {args.Add(terms.Name)}{phoneMatch}
            ORDER BY rank, c.name, c.id
            LIMIT {args.Add(take)}
            """;
    }
}
