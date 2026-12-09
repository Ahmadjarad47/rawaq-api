using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetReceiptPdf;

/// <summary>The receipt PDF of one payment of an order (permission orders.view, <c>lang</c> ar or en). A payment that does not belong to the order is <c>Order.PaymentNotFound</c> (R7).</summary>
public sealed record GetReceiptPdfQuery(Guid OrderId, Guid PaymentId, string? Lang) : IQuery<PdfFile>;
