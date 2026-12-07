using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.SendPurchaseOrder;

/// <summary>R14 and R15: sends a draft purchase order to the supplier (If-Match). It needs a supplier (<c>PurchaseOrder.SupplierRequired</c>) and a line (<c>PurchaseOrder.NoLines</c>). Adds the <c>stock</c> activity line.</summary>
public sealed record SendPurchaseOrderCommand(Guid Id, uint ExpectedVersion) : ICommand<PoResponse>, ITransactionalCommand;
