// The calls below are translated to SQL (lower(x) / strpos), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311, CA1862
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(IApplicationDbContext db, ICacheService cache)
    : IQueryHandler<GetProductsQuery, PagedList<ProductListItem>>
{
    public async ValueTask<Result<PagedList<ProductListItem>>> Handle(GetProductsQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;

        Task<PagedList<ProductListItem>> Load(CancellationToken token) => PagedList<ProductListItem>.CreateAsync(
            Sorted(Filtered(db.Products.AsNoTracking(), filter), filter.Sort).Select(p => new ProductListItem(
                p.Id,
                p.Slug,
                p.Type,
                p.Family,
                p.Name,
                p.NameEn,
                p.Width,
                p.Height,
                p.Price,
                p.Active,
                p.Colors.OrderBy(c => c.SortOrder).Select(c => c.Color).ToList(),
                p.Description,
                db.Boms.Any(b => b.Id == p.Id),
                db.CostProfiles.Any(c => c.Id == p.Id),
                p.Version)),
            request,
            token);

        // Free-text search has a low hit rate: it is never cached.
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "catalog",
            "products",
            ("active", filter.Active),
            ("type", filter.Type?.Trim()),
            ("family", filter.Family?.Trim()),
            ("sort", filter.Sort),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["products"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private static IQueryable<Product> Filtered(IQueryable<Product> products, ProductFilter filter)
    {
        if (filter.Active is { } active)
        {
            products = products.Where(p => p.Active == active);
        }

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var type = filter.Type.Trim();
            products = products.Where(p => p.Type == type);
        }

        if (!string.IsNullOrWhiteSpace(filter.Family))
        {
            var family = filter.Family.Trim();
            products = products.Where(p => p.Family == family);
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim().ToLowerInvariant();
            products = products.Where(p => p.Name.ToLower().Contains(q) || p.NameEn.ToLower().Contains(q) || p.Slug.Contains(q));
        }

        return products;
    }

    private static IOrderedQueryable<Product> Sorted(IQueryable<Product> products, string? sort)
    {
        var descending = sort?.StartsWith('-') == true;
        return (sort?.TrimStart('-')) switch
        {
            "price" => descending ? products.OrderByDescending(p => p.Price).ThenBy(p => p.Id) : products.OrderBy(p => p.Price).ThenBy(p => p.Id),
            "type" => descending ? products.OrderByDescending(p => p.Type).ThenBy(p => p.Name) : products.OrderBy(p => p.Type).ThenBy(p => p.Name),
            "family" => descending ? products.OrderByDescending(p => p.Family).ThenBy(p => p.Name) : products.OrderBy(p => p.Family).ThenBy(p => p.Name),
            _ => descending ? products.OrderByDescending(p => p.Name).ThenBy(p => p.Id) : products.OrderBy(p => p.Name).ThenBy(p => p.Id),
        };
    }
}
