using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Everything the invoice PDF prints (spec 13 section 6.1); the renderer decides nothing, it only lays this out.</summary>
public sealed record InvoiceDocument(
    DocumentLanguage Language,
    InvoiceKind Kind,
    string? InvoiceNo,
    DateOnly IssueDate,
    DateOnly DueDate,
    string OrderNo,
    DateOnly OrderDate,
    string CustomerName,
    string? CustomerPhone,
    string Site,
    int Stage,
    int DoorCount,
    IReadOnlyList<InvoiceLine> Lines,
    IReadOnlyList<InvoicePayment> Payments,
    decimal Total,
    decimal Paid,
    CompanyInfo Company,
    ContactInfo Contact)
{
    public decimal Due => Total - Paid;
}
