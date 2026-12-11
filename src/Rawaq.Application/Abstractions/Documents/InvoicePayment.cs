using Rawaq.Domain.Sales;

namespace Rawaq.Application.Abstractions.Documents;

public sealed record InvoicePayment(DateOnly Date, PaymentMethod Method, string ReceiptNo, decimal Amount);
