namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>A fixed price of a contractor next to the catalogue price of the product (both for the product's default size).</summary>
public sealed record ContractorPriceRow(Guid ProductId, string ProductName, string ProductNameEn, int DefaultWidth, int DefaultHeight, decimal CatalogPrice, decimal UnitPrice);
