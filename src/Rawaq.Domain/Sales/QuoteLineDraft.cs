namespace Rawaq.Domain.Sales;

/// <summary>One accessory as priced by the server (from the lookups, never from the request).</summary>
public sealed record QuoteAccessoryDraft(string Code, string Name, string NameEn, decimal Price);

/// <summary>A line as priced by the server: product snapshot, size, quantity, the scaled door price and the accessories.</summary>
public sealed record QuoteLineDraft(
    Guid ProductId,
    string ProductName,
    string ProductNameEn,
    string DoorType,
    string Family,
    string Color,
    int Width,
    int Height,
    int Qty,
    decimal UnitPrice,
    IReadOnlyList<QuoteAccessoryDraft> Accessories);
