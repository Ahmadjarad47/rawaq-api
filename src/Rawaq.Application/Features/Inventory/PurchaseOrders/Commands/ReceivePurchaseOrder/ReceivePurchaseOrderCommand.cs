using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ReceivePurchaseOrder;

/// <summary>
/// R17: receives a sent purchase order in full (If-Match). The items are locked in id order, one <c>in</c> move per line is posted (ref = the order number, source <c>po-receive</c>) and the order
/// is received. Part 23 (R10): with <c>cost_from_receipt</c> on, the cost of an item whose line price is greater than zero and different becomes that price (the last purchase price), and the
/// price history gets a <c>po-receive</c> row. Only a sent order can be received (<c>PurchaseOrder.InvalidTransition</c>). Adds the <c>stock</c> activity line.
/// </summary>
public sealed record ReceivePurchaseOrderCommand(Guid Id, uint ExpectedVersion) : ICommand<PoResponse>, ITransactionalCommand;
