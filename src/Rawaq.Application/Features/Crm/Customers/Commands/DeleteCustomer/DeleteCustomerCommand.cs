using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Crm.Customers.Commands.DeleteCustomer;

/// <summary>
/// R4, R11: deletes a customer nobody uses (every registered <c>IUsageCounter&lt;Customer&gt;</c> must say zero; the orders part registers
/// the orders counter); otherwise <c>Customer.InUse</c> with the usage per source, and the advice to switch the customer off instead.
/// </summary>
public sealed record DeleteCustomerCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
