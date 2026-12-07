namespace Rawaq.Application.Abstractions.Crm;

/// <summary>
/// What one customer's orders add up to (R5): all orders counted, the money of the orders that are not cancelled. Built with member
/// initialisers (not a constructor) so it can be the projection of a subquery that the customer list joins.
/// </summary>
public sealed record CustomerOrderTotals
{
    public required Guid CustomerId { get; init; }

    public required int Orders { get; init; }

    public required decimal Total { get; init; }

    public required decimal Paid { get; init; }
}
