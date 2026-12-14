using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Installed doors (spec 14 section 4.2): the code is matched by its START only (<c>ix_door_units_code_prefix</c>, a b-tree on <c>lower(code) COLLATE "C"</c> read in
/// code order and stopped at <c>take</c>), because there is one row per door — millions — and every code starts with its order number, so typing an
/// order number lists its doors. Exact = the whole code. The badge is the warranty on "today" (Kuwait).
/// </summary>
internal sealed class DoorUnitSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    public override string Type => "door-units";

    public override string Permission => Permissions.AftersalesView;

    public override int Order => 70;

    protected override string HitType => "door-unit";

    protected override string Route(Guid id) => $"/admin/aftersales?door={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take) => $"""
        SELECT u.id AS id, u.code AS title, NULL::text AS title_en, concat_ws(' · ', u.product_name_ar, to_char(u.installed_on, 'YYYY-MM-DD')) AS subtitle,
               CASE WHEN u.warranty_ends_on >= {args.Add(terms.Today)} THEN 'in-warranty' ELSE 'expired' END AS status,
               CASE WHEN lower(u.code) = {args.Add(terms.Lower)} THEN 0 ELSE 1 END AS rank
        FROM aftersales.door_units u
        WHERE lower(u.code) COLLATE "C" LIKE {args.Add(terms.Prefix)}
        ORDER BY lower(u.code) COLLATE "C"
        LIMIT {args.Add(take)}
        """;
}
