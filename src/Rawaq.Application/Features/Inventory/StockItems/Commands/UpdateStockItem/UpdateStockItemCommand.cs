using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.UpdateStockItem;

/// <summary>R1: edits the item's data (never its quantity: <c>QtySent</c> is refused with <c>StockItem.QtyNotEditable</c>). The row is locked first, so an edit never races a move.</summary>
public sealed record UpdateStockItemCommand(
    Guid Id,
    string Name,
    string Category,
    string Unit,
    decimal? MinQty,
    decimal? Cost,
    string? Supplier,
    string? MaterialKey,
    bool? Active,
    int? LeadDays,
    bool QtySent,
    uint ExpectedVersion) : ICommand<StockItemResponse>, ITransactionalCommand, IStockItemDraftCommand;
