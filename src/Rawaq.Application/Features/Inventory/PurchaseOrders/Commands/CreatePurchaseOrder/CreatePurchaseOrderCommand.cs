using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

/// <summary>A new draft purchase order numbered <c>PO-NNNN</c> from the counter (R14 starts at draft). The supplier may be empty until the order is sent (R15); each item must exist.</summary>
public sealed record CreatePurchaseOrderCommand(string? Supplier, DateOnly? Date, DateOnly? ExpectedDate, string? Notes, IReadOnlyList<PoLineInput>? Lines)
    : ICommand<PoResponse>, ITransactionalCommand, IPoDraftCommand;
