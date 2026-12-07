using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerStats;

/// <summary>R5: what the orders of a customer add up to (cached, tags <c>customers</c> and <c>customers:{id}</c>; an order change drops both).</summary>
public sealed record GetCustomerStatsQuery(Guid Id) : ICachedQuery<CustomerStatsResponse>
{
    public string CacheKey => CacheKeys.For("crm", "customers-stats", ("id", Id));

    public IReadOnlyCollection<string> Tags => ["customers", $"customers:{Id}"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
