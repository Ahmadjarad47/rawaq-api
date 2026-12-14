using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Application.Features.Search.Global.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Search.Global.Sources;

/// <summary>
/// Products (spec 14 section 4.2): the Arabic and English names and the slug, normalised together. The catalog is small (a sequential scan), so no index.
/// The view key is <c>catalog.view</c> (the catalog page of the admin menu).
/// </summary>
internal sealed class ProductSearchSource(IRawSql sql) : SqlSearchSource(sql)
{
    private static readonly string AllKey = ArabicSearch.SqlTranslate("p.name || ' ' || p.name_en || ' ' || p.slug");
    private static readonly string NameKey = ArabicSearch.SqlTranslate("p.name");

    public override string Type => "products";

    public override string Permission => "catalog.view";

    public override int Order => 90;

    protected override string HitType => "product";

    protected override string Route(Guid id) => $"/admin/catalog?open={id}";

    protected override string Statement(SearchTerms terms, SearchSql args, int take)
    {
        var normalized = args.Add(terms.Normalized);
        var namePrefix = args.Add(terms.NamePrefix);
        return $"""
            SELECT p.id AS id, p.name AS title, p.name_en AS title_en, p.slug AS subtitle, CASE WHEN p.active THEN 'active' ELSE 'inactive' END AS status,
                   CASE WHEN {NameKey} = {normalized} OR lower(p.name_en) = {normalized} OR lower(p.slug) = {normalized} THEN 0
                        WHEN {NameKey} LIKE {namePrefix} OR lower(p.name_en) LIKE {namePrefix} OR lower(p.slug) LIKE {namePrefix} THEN 1
                        ELSE 2 END AS rank
            FROM catalog.products p
            WHERE {AllKey} LIKE {args.Add(terms.Name)}
            ORDER BY rank, p.name, p.id
            LIMIT {args.Add(take)}
            """;
    }
}
