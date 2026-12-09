using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Everything the receipt PDF prints (spec 13 section 6.2). RemainingAfter is the order's balance once this payment is counted.</summary>
public sealed record ReceiptDocument(
    DocumentLanguage Language,
    string ReceiptNo,
    DateOnly Date,
    string CustomerName,
    decimal Amount,
    PaymentMethod Method,
    string OrderNo,
    string? InvoiceNo,
    decimal RemainingAfter,
    CompanyInfo Company);
