using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;

/// <summary>R14: cancels a draft or a sent purchase order (If-Match); a received or cancelled one is <c>PurchaseOrder.InvalidTransition</c>. Adds the <c>stock</c> activity line.</summary>
public sealed record CancelPurchaseOrderCommand(Guid Id, uint ExpectedVersion) : ICommand<PoResponse>, ITransactionalCommand;
