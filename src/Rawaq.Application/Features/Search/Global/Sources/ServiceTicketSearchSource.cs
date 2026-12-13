using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Service tickets (spec 14 section 4.2): the number and the normalised caller name together (<c>ix_service_tickets_search_trgm</c>; a number is the
/// same text normalised or not) and the caller's phone. Exact = the number or the ticket's phone.
/// </summary>
internal sealed class ServiceTicketSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string TextKey = "lower(t.no) || ' ' || " + ArabicSearch.SqlTranslate("t.contact_name");
    private static readonly string NameKey = ArabicSearch.SqlTranslate("t.contact_name");

    public override string Type => "service-tickets";

    public override string Permission => Permissions.AftersalesView;

    public override int Order => 60;

    protected override string HitType => "service-ticket";

    protected override string Route(Guid id) => $"/admin/aftersales?ticket={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var phoneMatch = terms.IsPhone ? $" OR t.contact_phone_digits LIKE {args.Add(terms.PhoneContains)}" : string.Empty;
        var phoneExact = terms.IsPhone ? $" OR t.contact_phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        return $"""
            SELECT t.id AS id, t.no AS title, NULL::text AS title_en, concat_ws(' · ', t.contact_name, u.code) AS subtitle, t.status AS status,
                   CASE WHEN lower(t.no) = {args.Add(terms.Lower)}{phoneExact} THEN 0
                        WHEN lower(t.no) LIKE {args.Add(terms.Prefix)} OR {NameKey} LIKE {args.Add(terms.NamePrefix)} THEN 1
                        ELSE 2 END AS rank
            FROM aftersales.service_tickets t LEFT JOIN aftersales.door_units u ON u.id = t.door_unit_id
            WHERE ({TextKey}) LIKE {args.Add(terms.Name)}{phoneMatch}
            ORDER BY rank, t.created_at DESC, t.no DESC
            LIMIT {args.Add(take)}
            """;
    }
}
