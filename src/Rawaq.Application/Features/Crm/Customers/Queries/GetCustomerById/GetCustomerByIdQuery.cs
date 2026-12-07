using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerById;

/// <summary>One customer (cached by id for 10 minutes, tag <c>customers:{id}</c>).</summary>
public sealed record GetCustomerByIdQuery(Guid Id) : ICachedQuery<CustomerResponse>
{
    public string CacheKey => CacheKeys.For("crm", "customers", ("id", Id));

    public IReadOnlyCollection<string> Tags => ["customers", $"customers:{Id}"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
