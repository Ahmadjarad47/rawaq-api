using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Sales.Orders.Commands.IssueInvoice;

/// <summary>
/// Fixes the invoice number of an order (spec 13 R1 to R3, permission accounting.create). Idempotent: an order that already has one answers with it. The version
/// is the order's (If-Match); the order's ETag moves, an <c>orders/updated</c> event goes out and an activity line is written.
/// </summary>
public sealed record IssueInvoiceCommand(Guid OrderId, uint ExpectedVersion) : ICommand<IssueInvoiceResponse>, ITransactionalCommand;
