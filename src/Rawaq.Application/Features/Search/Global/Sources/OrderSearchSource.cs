using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Orders (spec 14 section 4.2): two branches, each ranked, sorted and cut at <c>take</c> on its own so neither ever sorts the whole table — the number and
/// the site (<c>ix_orders_search_trgm</c>), and the orders of the customers whose normalised name or phone matches (their trigram indexes, then
/// <c>(customer_id, order_date)</c>). The two short lists are merged (the best rank of an order wins) and only then joined to the customer for the
/// subtitle. Exact = the number; prefix = the number or the customer's name starts with the text, or the customer's phone is the phone typed.
/// </summary>
internal sealed class OrderSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    public override string Type => "orders";

    public override string Permission => Permissions.OrdersView;

    public override int Order => 10;

    protected override string HitType => "order";

    protected override string Route(Guid id) => $"/admin/orders?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var limit = args.Add(take);
        var phoneMatch = terms.IsPhone ? $" OR c.phone_digits LIKE {args.Add(terms.PhoneContains)} OR c.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        var phoneExact = terms.IsPhone ? $" OR c.phone_digits = ANY({args.Add(terms.PhoneCandidates.ToArray())})" : string.Empty;
        return $"""
            WITH by_no AS (
                SELECT o.id, o.order_date, o.order_no,
                       CASE WHEN lower(o.order_no) = {args.Add(terms.Lower)} THEN 0 WHEN lower(o.order_no) LIKE {args.Add(terms.Prefix)} THEN 1 ELSE 2 END AS rank
                FROM sales.orders o
                WHERE lower(o.order_no || ' ' || o.site) LIKE {args.Add(terms.Text)}
                ORDER BY rank, o.order_date DESC, o.order_no DESC
                LIMIT {limit}
            ), by_customer AS (
                SELECT o.id, o.order_date, o.order_no,
                       CASE WHEN c.name_search LIKE {args.Add(terms.NamePrefix)}{phoneExact} THEN 1 ELSE 2 END AS rank
                FROM crm.customers c JOIN sales.orders o ON o.customer_id = c.id
                WHERE c.name_search LIKE {args.Add(terms.Name)}{phoneMatch}
                ORDER BY rank, o.order_date DESC, o.order_no DESC
                LIMIT {limit}
            ), best AS (
                SELECT DISTINCT ON (id) id, order_date, order_no, rank
                FROM (SELECT * FROM by_no UNION ALL SELECT * FROM by_customer) m
                ORDER BY id, rank
            )
            SELECT o.id AS id, o.order_no AS title, NULL::text AS title_en, c.name || ' · ' || o.site AS subtitle, o.status AS status, b.rank AS rank
            FROM best b JOIN sales.orders o ON o.id = b.id JOIN crm.customers c ON c.id = o.customer_id
            ORDER BY b.rank, b.order_date DESC, b.order_no DESC
            LIMIT {limit}
            """;
    }
}
