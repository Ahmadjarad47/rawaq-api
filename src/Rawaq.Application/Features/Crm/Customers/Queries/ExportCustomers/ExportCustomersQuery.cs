using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Crm.Customers.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.ExportCustomers;

/// <summary>The customers of a list filter as CSV (UTF-8 with a byte order mark, at most 50,000 rows). Not cached.</summary>
public sealed record ExportCustomersQuery(CustomerFilter Filter, string? Format = null) : IQuery<ExportFile>;
