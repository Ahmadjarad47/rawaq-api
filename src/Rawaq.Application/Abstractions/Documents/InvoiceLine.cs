namespace Rawaq.Application.Abstractions.Documents;

/// <summary>A row of the invoice table: the product name in the document language, the color name and size for the small line under it.</summary>
public sealed record InvoiceLine(int No, string Name, string? Color, int? Width, int? Height, int Qty, decimal UnitPrice, decimal Total);
