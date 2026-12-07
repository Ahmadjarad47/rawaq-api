using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>A quote row of the admin list.</summary>
public sealed record QuoteListItem(
    Guid Id,
    string No,
    string CustomerName,
    string Phone,
    string? City,
    QuoteSource Source,
    int DoorCount,
    decimal Total,
    DateOnly? Eta,
    QuoteStatus Status,
    DateTimeOffset CreatedAt,
    Guid? OrderId,
    uint Version);
