using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>Issue vouchers (spec 14 section 4.2): the voucher number and the number of its order (a small table; the order by its primary key). Exact = the voucher number.</summary>
internal sealed class VoucherSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    public override string Type => "vouchers";

    public override string Permission => Permissions.VouchersView;

    public override int Order => 120;

    protected override string HitType => "voucher";

    protected override string Route(Guid id) => $"/admin/vouchers?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var lower = args.Add(terms.Lower);
        var text = args.Add(terms.Text);
        return $"""
            SELECT v.id AS id, v.no AS title, NULL::text AS title_en, concat_ws(' · ', o.order_no, to_char(v.voucher_date, 'YYYY-MM-DD')) AS subtitle, v.status AS status,
                   CASE WHEN lower(v.no) = {lower} THEN 0
                        WHEN lower(v.no) LIKE {args.Add(terms.Prefix)} OR lower(o.order_no) = {lower} THEN 1
                        ELSE 2 END AS rank
            FROM inventory.vouchers v LEFT JOIN sales.orders o ON o.id = v.order_id
            WHERE lower(v.no) LIKE {text} OR lower(o.order_no) LIKE {text}
            ORDER BY rank, v.voucher_date DESC, v.no DESC
            LIMIT {args.Add(take)}
            """;
    }
}
