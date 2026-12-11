using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>
/// A project row of the list (spec 20 section 5). The money figures are added up from the orders that are not cancelled: <c>Total</c> of all of them, <c>Invoiced</c> of the ones with an
/// invoice number, <c>Paid</c>, <c>Due</c> = total - paid, <c>RetentionHeld</c> = the retention percent of the invoiced total (zero once released). <c>Version</c> is the ETag.
/// </summary>
public sealed record ProjectListItem(
    Guid Id,
    string No,
    string Name,
    Guid CustomerId,
    string CustomerName,
    string Site,
    ProjectStatus Status,
    int OrdersCount,
    decimal Total,
    decimal Invoiced,
    decimal Paid,
    decimal Due,
    decimal RetentionHeld,
    DateOnly? ExpectedHandover,
    uint Version);
