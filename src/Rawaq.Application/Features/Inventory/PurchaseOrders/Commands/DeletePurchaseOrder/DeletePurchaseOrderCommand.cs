using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.DeletePurchaseOrder;

/// <summary>R16: deletes a draft or cancelled purchase order (If-Match) with its lines. A sent or received one stays (<c>PurchaseOrder.NotDeletable</c>).</summary>
public sealed record DeletePurchaseOrderCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
