using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Infrastructure.Catalog;

/// <summary>
/// Part 03 topics and tags (spec 03 section 6; the table in spec 00 section 4.3). Only the roots are mapped; the colours and the BOM lines are
/// children that touch their root. A product change also drops the derived <c>public-catalog</c>, the lists that show its name and price
/// (<c>cost-profiles</c>, <c>boms</c>), <c>reports</c> and <c>eta</c> (only active products count in the door minutes); a BOM change drops <c>cost-profiles</c> (the suggested material cost) and <c>eta</c>
/// (door minutes). A cost profile change also drops <c>profit</c>: the stored unit costs the profit figures read (a stock change drops
/// <c>cost-profiles</c> for the suggested costs, but not <c>profit</c>, so a stock move does not recompute the profit). Cost profile and BOM share the product id, so their topic id is the product id.
/// </summary>
public sealed class CatalogChangeMap : ChangeMap
{
    public CatalogChangeMap()
    {
        Map<Product>("products", e => e.Id, _ => ["public-catalog", "reports", "cost-profiles", "boms", "eta"]);
        Map<CostProfile>("cost-profiles", e => e.Id, _ => ["reports", "profit"]);
        Map<Bom>("boms", e => e.Id, _ => ["cost-profiles", "eta"]);

        // Part 28 (section 6): a media change is a change of its product (topic and id), but it never touches the product row or its version (section 2.1).
        Map<ProductMedia>("products", m => m.ProductId, _ => ["public-catalog"]);
    }
}
