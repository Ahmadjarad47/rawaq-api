using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Customers (spec 14 section 4.2): <c>name_search</c>, <c>lower(email)</c> (<c>ix_customers_email_trgm</c>) and <c>phone_digits</c>, all trigram indexed.
/// Exact = the whole normalised name, the e-mail or the phone; prefix = the name starts with the text.
/// </summary>
internal sealed class CustomerSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    public override string Type => "customers";

    public override string Permission => Permissions.CustomersView;

    public override int Order => 30;

    protected override string HitType => "customer";

    protected override string Route(Guid id) => $"/admin/customers?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var phoneMatch = terms.IsPhone ? $" OR c.phone_digits LIKE {args.Add(terms.PhoneContains)} OR c.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        var phoneExact = terms.IsPhone ? $" OR c.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        return $"""
            SELECT c.id AS id, c.name AS title, NULL::text AS title_en, concat_ws(' · ', nullif(c.phone, ''), c.city) AS subtitle, c.status AS status,
                   CASE WHEN c.name_search = {args.Add(terms.Normalized)} OR lower(c.email) = {args.Add(terms.Lower)}{phoneExact} THEN 0
                        WHEN c.name_search LIKE {args.Add(terms.NamePrefix)} THEN 1
                        ELSE 2 END AS rank
            FROM crm.customers c
            WHERE c.name_search LIKE {args.Add(terms.Name)} OR lower(c.email) LIKE {args.Add(terms.Text)}{phoneMatch}
            ORDER BY rank, c.name, c.id
            LIMIT {args.Add(take)}
            """;
    }
}
