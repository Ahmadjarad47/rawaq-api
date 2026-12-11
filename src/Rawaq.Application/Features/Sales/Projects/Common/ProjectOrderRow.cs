using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>An order of a project as the project page lists it: one phase or floor.</summary>
public sealed record ProjectOrderRow(Guid Id, string No, string? Phase, int Stage, OrderStatus Status, decimal Total, decimal Paid, decimal Due, string? InvoiceNo);
