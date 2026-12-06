using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Products.Common;

namespace Rawaq.Application.Features.Catalog.Products.Queries.GetProductById;

/// <summary>One product with its colours (cached by id for 10 minutes, tag <c>products:{id}</c>).</summary>
public sealed record GetProductByIdQuery(Guid Id) : ICachedQuery<ProductResponse>
{
    public string CacheKey => CacheKeys.For("catalog", "product", ("id", Id));

    public IReadOnlyCollection<string> Tags => [$"products:{Id}"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
