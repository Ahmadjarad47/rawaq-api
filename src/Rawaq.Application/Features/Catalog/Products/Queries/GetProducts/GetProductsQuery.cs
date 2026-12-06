using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Catalog.Products.Common;

namespace Rawaq.Application.Features.Catalog.Products.Queries.GetProducts;

/// <summary>A page of products (all, active and inactive). Cached (tag <c>products</c>, 5 minutes) unless the free-text filter <c>Q</c> is used.</summary>
public sealed record GetProductsQuery(ProductFilter Filter, int Page, int PageSize) : IQuery<PagedList<ProductListItem>>;
