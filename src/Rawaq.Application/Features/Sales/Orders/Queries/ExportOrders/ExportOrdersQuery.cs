using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.ExportOrders;

/// <summary>The orders of a list filter and sort as CSV (UTF-8 with a byte order mark, at most 50,000 rows, columns of the front end <c>ordersCsv</c>). Not cached.</summary>
public sealed record ExportOrdersQuery(OrderFilter Filter, string? Format = null) : IQuery<ExportFile>, IOrderFilterQuery;
