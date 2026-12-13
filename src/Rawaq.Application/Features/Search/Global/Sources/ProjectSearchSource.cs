using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Contract projects (spec 14 section 4.2): the number, <c>name_search</c> (trigram indexed) and the normalised site. The view key is <c>orders.view</c>
/// like spec 20. Exact = the number or the whole name.
/// </summary>
internal sealed class ProjectSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string SiteKey = ArabicSearch.SqlTranslate("p.site");

    public override string Type => "projects";

    public override string Permission => Permissions.OrdersView;

    public override int Order => 50;

    protected override string HitType => "project";

    protected override string Route(Guid id) => $"/admin/projects/{id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var name = args.Add(terms.Name);
        return $"""
            SELECT p.id AS id, p.name AS title, NULL::text AS title_en, concat_ws(' · ', p.no, nullif(p.site, '')) AS subtitle, p.status AS status,
                   CASE WHEN lower(p.no) = {args.Add(terms.Lower)} OR p.name_search = {args.Add(terms.Normalized)} THEN 0
                        WHEN lower(p.no) LIKE {args.Add(terms.Prefix)} OR p.name_search LIKE {args.Add(terms.NamePrefix)} THEN 1
                        ELSE 2 END AS rank
            FROM sales.contract_projects p
            WHERE lower(p.no) LIKE {args.Add(terms.Text)} OR p.name_search LIKE {name} OR {SiteKey} LIKE {name}
            ORDER BY rank, p.created_at DESC, p.no DESC
            LIMIT {args.Add(take)}
            """;
    }
}
