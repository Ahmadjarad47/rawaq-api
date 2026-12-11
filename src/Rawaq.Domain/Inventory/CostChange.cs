using Rawaq.Domain.Common;

namespace Rawaq.Domain.Inventory;

/// <summary>
/// One change of a stock item's cost (<c>inventory.cost_changes</c>, spec 23): append only, never edited or deleted from the API. It is written in the same transaction
/// as the item change, and only when the cost really changed (R9). It is the price history of the material and what the margin watch reads to name the material that
/// pulled a margin down (R7). An <see cref="Entity"/> (not auditable): the table is its own trail.
/// </summary>
public sealed class CostChange : Entity
{
    public const int SourceRefMaxLength = 40;

    private CostChange(Guid stockItemId, decimal oldCost, decimal newCost, CostChangeSource source, Guid? sourceId, string? sourceRef, DateTimeOffset at, Guid? by)
    {
        StockItemId = stockItemId;
        OldCost = oldCost;
        NewCost = newCost;
        Source = source;
        SourceId = sourceId;
        SourceRef = string.IsNullOrWhiteSpace(sourceRef) ? null : sourceRef.Trim();
        ChangedAt = at;
        ChangedBy = by;
    }

    private CostChange()
    {
    }

    public Guid StockItemId { get; private set; }

    public decimal OldCost { get; private set; }

    public decimal NewCost { get; private set; }

    public CostChangeSource Source { get; private set; }

    /// <summary>The purchase order of a <see cref="CostChangeSource.PoReceive"/> change.</summary>
    public Guid? SourceId { get; private set; }

    /// <summary>The number to show for <see cref="SourceId"/> (<c>PO-…</c>).</summary>
    public string? SourceRef { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public Guid? ChangedBy { get; private set; }

    /// <summary>The change as a percentage of the old cost (0 when the old cost was zero), to two decimals.</summary>
    public decimal ChangePct => ChangePctOf(OldCost, NewCost);

    public static decimal ChangePctOf(decimal oldCost, decimal newCost) =>
        oldCost > 0 ? decimal.Round((newCost - oldCost) / oldCost * 100m, 2) : 0m;

    /// <summary>The row for a change, or null when the cost is the same (R9: nothing is written for an unchanged cost).</summary>
    public static CostChange? Record(
        Guid stockItemId, decimal oldCost, decimal newCost, CostChangeSource source, Guid? sourceId, string? sourceRef, DateTimeOffset at, Guid? by) =>
        oldCost == newCost ? null : new CostChange(stockItemId, oldCost, newCost, source, sourceId, sourceRef, at, by);
}
