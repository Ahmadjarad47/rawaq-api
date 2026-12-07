using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Commands.CreateCustomer;

/// <summary>R1 to R3: adds a customer (a new one needs an active type) and writes the <c>customer</c> activity line in the same transaction. A missing status means active.</summary>
public sealed record CreateCustomerCommand(string Name, string Type, string Phone, string? Email, string? City, CustomerStatus? Status, string? Notes)
    : ICommand<CustomerResponse>, ITransactionalCommand;
