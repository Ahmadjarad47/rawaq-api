using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Commands.UpdateCustomer;

/// <summary>R1 to R3, R11: edits a customer (also switches it on or off with the status; a missing status keeps the current one). Only a changed type has to be active.</summary>
public sealed record UpdateCustomerCommand(
    Guid Id, string Name, string Type, string Phone, string? Email, string? City, CustomerStatus? Status, string? Notes, uint ExpectedVersion)
    : ICommand<CustomerResponse>, ITransactionalCommand;
