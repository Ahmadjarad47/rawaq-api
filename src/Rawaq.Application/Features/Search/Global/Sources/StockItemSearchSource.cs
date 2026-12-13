using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Stock items (spec 14 section 4.2): <c>name_search</c> (<c>ix_stock_items_name_search</c>) and the normalised supplier. The badge is the level of
/// spec 09 (<c>out</c> at zero or below, <c>low</c> up to the minimum, else <c>ok</c>), or <c>inactive</c>.
/// </summary>
internal sealed class StockItemSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string SupplierKey = ArabicSearch.SqlTranslate("coalesce(i.supplier, '')");

    public override string Type => "stock-items";

    public override string Permission => Permissions.StockView;

    public override int Order => 100;

    protected override string HitType => "stock-item";

    protected override string Route(Guid id) => $"/admin/stock?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take) => $"""
        SELECT i.id AS id, i.name AS title, NULL::text AS title_en, concat_ws(' · ', i.supplier, i.unit) AS subtitle,
               CASE WHEN NOT i.active THEN 'inactive' WHEN i.qty <= 0 THEN 'out' WHEN i.qty <= i.min_qty THEN 'low' ELSE 'ok' END AS status,
               CASE WHEN i.name_search = {args.Add(terms.Normalized)} THEN 0
                    WHEN i.name_search LIKE {args.Add(terms.NamePrefix)} THEN 1
                    ELSE 2 END AS rank
        FROM inventory.stock_items i
        WHERE i.name_search LIKE {args.Add(terms.Name)} OR {SupplierKey} LIKE {args.Add(terms.Name)}
        ORDER BY rank, i.name, i.id
        LIMIT {args.Add(take)}
        """;
}
