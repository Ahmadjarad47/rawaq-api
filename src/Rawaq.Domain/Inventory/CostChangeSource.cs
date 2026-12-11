namespace Rawaq.Domain.Inventory;

/// <summary>What changed a stock item's cost (kebab-case text, part 23): a person editing the item, a purchase order receipt, or a data import.</summary>
public enum CostChangeSource
{
    Manual = 0,
    PoReceive = 1,
    Import = 2,
}
