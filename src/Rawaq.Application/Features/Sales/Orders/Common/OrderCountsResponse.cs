namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// The tab counters of the orders screen: the five status counters are mutually exclusive and add up to <c>All</c>; <c>Stages</c> are the active orders
/// in each of the six stages (index 0..5).
/// </summary>
public sealed record OrderCountsResponse(int All, int Pending, int InProgress, int Completed, int Cancelled, int Overdue, IReadOnlyList<int> Stages);
