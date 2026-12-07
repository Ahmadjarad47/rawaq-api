using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>A customer row of the list with the order statistics (R5): <c>orders</c> counts every order, the money counts the orders that are not cancelled.</summary>
public sealed record CustomerListItem(
    Guid Id,
    string Name,
    string Type,
    string Phone,
    string? Email,
    string? City,
    CustomerStatus Status,
    DateTimeOffset CreatedAt,
    int Orders,
    decimal Total,
    decimal Paid,
    decimal Outstanding,
    uint Version);
