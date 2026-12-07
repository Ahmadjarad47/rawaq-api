using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.DeleteStockItem;

/// <summary>R7: deletes an item nothing uses (no move, no voucher or order line, no BOM line). A used item is refused with <c>StockItem.InUse</c> and the per-source numbers: deactivate it instead.</summary>
public sealed record DeleteStockItemCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
