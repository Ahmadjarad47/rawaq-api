using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>Purchase orders (spec 14 section 4.2): the number and the normalised supplier (a small table). Exact = the number.</summary>
internal sealed class PurchaseOrderSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string SupplierKey = ArabicSearch.SqlTranslate("p.supplier");

    public override string Type => "purchase-orders";

    public override string Permission => Permissions.PurchasingView;

    public override int Order => 110;

    protected override string HitType => "purchase-order";

    protected override string Route(Guid id) => $"/admin/purchasing?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take) => $"""
        SELECT p.id AS id, p.no AS title, NULL::text AS title_en, concat_ws(' · ', nullif(p.supplier, ''), to_char(p.po_date, 'YYYY-MM-DD')) AS subtitle, p.status AS status,
               CASE WHEN lower(p.no) = {args.Add(terms.Lower)} THEN 0
                    WHEN lower(p.no) LIKE {args.Add(terms.Prefix)} OR {SupplierKey} LIKE {args.Add(terms.NamePrefix)} THEN 1
                    ELSE 2 END AS rank
        FROM inventory.purchase_orders p
        WHERE lower(p.no) LIKE {args.Add(terms.Text)} OR {SupplierKey} LIKE {args.Add(terms.Name)}
        ORDER BY rank, p.po_date DESC, p.no DESC
        LIMIT {args.Add(take)}
        """;
}
