using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Commands.CreateStockItem;

/// <summary>
/// R1: a new stock item with a zero balance, or with the opening balance in <c>OpeningQty</c> (one <c>adjust</c> move with source <c>opening</c> and ref <c>OPEN</c>, in the same transaction).
/// A client that sends <c>qty</c> instead gets <c>StockItem.QtyNotEditable</c>. The category must be an active <c>stock-category</c> and the material key free (R8).
/// </summary>
public sealed record CreateStockItemCommand(
    string Name,
    string Category,
    string Unit,
    decimal? MinQty,
    decimal? Cost,
    string? Supplier,
    string? MaterialKey,
    bool? Active,
    int? LeadDays,
    decimal? OpeningQty,
    bool QtySent) : ICommand<StockItemResponse>, ITransactionalCommand, IStockItemDraftCommand;
