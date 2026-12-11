using Rawaq.Domain.Common;

namespace Rawaq.Domain.Sales;

/// <summary>Invoice errors (spec 13 section 4). A cancelled order uses <c>Order.Cancelled</c> and a payment that is not the order's <c>Order.PaymentNotFound</c>.</summary>
public static class InvoiceErrors
{
    /// <summary>R3.</summary>
    public static readonly Error Empty = Error.Conflict("Invoice.Empty", "لا تُصدَر فاتورة لطلب بدون بنود أو مجموعه صفر.");
}
