namespace Rawaq.Domain.Sales;

/// <summary>The customer side of a quote request, already trimmed by the handler.</summary>
public sealed record QuoteDraft(string CustomerName, string Phone, string? Email, string? City, string? Notes, QuoteSource Source, DateOnly? Eta);
