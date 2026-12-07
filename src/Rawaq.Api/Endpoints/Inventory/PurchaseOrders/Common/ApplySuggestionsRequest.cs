namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.Common;

/// <summary>The body of applying the reorder suggestions: <c>includeBom</c> adds the shortage of the active orders (false when missing).</summary>
public sealed record ApplySuggestionsRequest(bool? IncludeBom);
