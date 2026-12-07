using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ReceivePurchaseOrder;

/// <summary>
/// R17: receives a sent purchase order in full (If-Match). The items are locked in id order, one <c>in</c> move per line is posted (ref = the order number, source <c>po-receive</c>) and the order
/// is received; the cost of an item is not changed. Only a sent order can be received (<c>PurchaseOrder.InvalidTransition</c>). Adds the <c>stock</c> activity line.
/// </summary>
public sealed record ReceivePurchaseOrderCommand(Guid Id, uint ExpectedVersion) : ICommand<PoResponse>, ITransactionalCommand;
