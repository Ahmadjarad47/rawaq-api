namespace Rawaq.Application.Abstractions.Inventory;

/// <summary>
/// The catalog view of the stock items (spec 03 section 4, R13 and the BOM cost). Part 03 shipped a placeholder that knew no items;
/// part 07 replaced it with the real reader over <c>inventory.stock_items</c> (always available). When <see cref="IsAvailable"/> is false the BOM keeps its lines
/// unchecked and reports no cost (<c>costAvailable: false</c>).
/// </summary>
public interface IStockItemReader
{
    bool IsAvailable { get; }

    /// <summary>The stock items with these ids that exist (a missing id is simply absent from the result).</summary>
    Task<IReadOnlyList<StockItemInfo>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
