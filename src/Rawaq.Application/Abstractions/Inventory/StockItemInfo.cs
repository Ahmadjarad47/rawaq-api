namespace Rawaq.Application.Abstractions.Inventory;

/// <summary>What the catalog needs to know about a stock item: its name, unit, unit cost and whether it is active.</summary>
public sealed record StockItemInfo(Guid Id, string Name, string Unit, decimal Cost, bool Active);
