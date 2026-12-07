namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>What a create and an edit of a purchase order have in common, as the client sent it (nullable where a missing value is a field error).</summary>
public interface IPoDraftCommand
{
    string? Supplier { get; }

    DateOnly? Date { get; }

    DateOnly? ExpectedDate { get; }

    string? Notes { get; }

    IReadOnlyList<PoLineInput>? Lines { get; }
}
