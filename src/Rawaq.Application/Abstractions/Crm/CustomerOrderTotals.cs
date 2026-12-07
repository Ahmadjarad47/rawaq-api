namespace Rawaq.Application.Abstractions.Crm;

/// <summary>What one customer's orders add up to (R5): all orders counted, the money of the orders that are not cancelled.</summary>
public sealed record CustomerOrderTotals(Guid CustomerId, int Orders, decimal Total, decimal Paid);
