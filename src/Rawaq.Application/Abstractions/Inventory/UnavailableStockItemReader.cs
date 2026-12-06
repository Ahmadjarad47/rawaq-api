namespace Rawaq.Application.Abstractions.Inventory;

/// <summary>The default reader until the inventory part exists: nothing can be checked and no cost is known.</summary>
public sealed class UnavailableStockItemReader : IStockItemReader
{
    public bool IsAvailable => false;

    public Task<IReadOnlyList<StockItemInfo>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StockItemInfo>>([]);
}
