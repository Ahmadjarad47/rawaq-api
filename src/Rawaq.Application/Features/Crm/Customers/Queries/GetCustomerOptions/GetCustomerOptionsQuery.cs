using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerOptions;

/// <summary>The picker of the order form: active customers by name (text search with <c>Q</c>), at most <c>Limit</c> (50, 20 by default), plus <c>IncludeId</c> even when inactive. Not cached.</summary>
public sealed record GetCustomerOptionsQuery(string? Q, int? Limit, Guid? IncludeId) : IQuery<IReadOnlyList<CustomerOption>>;
