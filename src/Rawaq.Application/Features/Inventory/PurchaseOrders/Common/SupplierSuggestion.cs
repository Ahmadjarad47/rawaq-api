namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>The suggested lines of one supplier (an empty supplier name for the items that have none) and their total.</summary>
public sealed record SupplierSuggestion(string Supplier, IReadOnlyList<SuggestionLine> Lines, decimal Total);
