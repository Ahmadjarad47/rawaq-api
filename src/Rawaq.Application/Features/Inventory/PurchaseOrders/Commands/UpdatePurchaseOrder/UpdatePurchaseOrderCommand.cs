using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;

/// <summary>R16: replaces the supplier, the dates, the notes and the lines of a draft purchase order (If-Match). A sent, received or cancelled one is <c>PurchaseOrder.NotEditable</c>.</summary>
public sealed record UpdatePurchaseOrderCommand(
    Guid Id,
    string? Supplier,
    DateOnly? Date,
    DateOnly? ExpectedDate,
    string? Notes,
    IReadOnlyList<PoLineInput>? Lines,
    uint ExpectedVersion) : ICommand<PoResponse>, ITransactionalCommand, IPoDraftCommand;
