namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>The fields a create and an edit share. <c>QtySent</c> is true when the client sent a quantity (R1: a quantity is changed by a move, never by editing the item).</summary>
public interface IStockItemDraftCommand
{
    string Name { get; }

    string Category { get; }

    string Unit { get; }

    decimal? MinQty { get; }

    decimal? Cost { get; }

    string? Supplier { get; }

    string? MaterialKey { get; }

    bool? Active { get; }

    int? LeadDays { get; }

    bool QtySent { get; }
}
