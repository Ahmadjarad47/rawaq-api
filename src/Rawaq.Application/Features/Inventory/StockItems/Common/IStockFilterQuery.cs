namespace Rawaq.Application.Features.Inventory.StockItems.Common;

/// <summary>A query that carries the stock list filter (the list and the export), so one validator serves both.</summary>
public interface IStockFilterQuery
{
    StockFilter Filter { get; }
}
