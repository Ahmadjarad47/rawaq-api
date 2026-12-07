using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomers;

/// <summary>
/// A page of customers with their order statistics (R5, R9). Cached (tag <c>customers</c>, 5 minutes) unless the free-text filter <c>Q</c>
/// is used: a search has a low hit rate.
/// </summary>
public sealed record GetCustomersQuery(CustomerFilter Filter, int Page, int PageSize) : IQuery<PagedList<CustomerListItem>>;
