using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetInvoicePdf;

/// <summary>
/// The invoice PDF of an order (permission orders.view, <c>lang</c> ar or en). Before the invoice is issued it is a proforma with no number (R4); an issued
/// one on a cancelled order carries the cancelled stamp (R5). Generated on every request, never cached.
/// </summary>
public sealed record GetInvoicePdfQuery(Guid OrderId, string? Lang) : IQuery<PdfFile>;
