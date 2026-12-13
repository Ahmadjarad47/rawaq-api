namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// The filters of the order list and the export (spec 06 section 5). <c>Status</c> is <c>all</c> (the default), <c>pending</c>, <c>in-progress</c>,
/// <c>completed</c>, <c>cancelled</c> or <c>overdue</c>, mutually exclusive like the derived status key (a late order is <c>overdue</c>, not pending).
/// <c>Active</c> keeps the pending and in-progress orders (true) or the others (false). <c>Pay</c> is the payment state. <c>DueWithinDays</c> is the active
/// orders due from today to today plus N. <c>From</c> and <c>To</c> are order dates (inclusive). <c>Q</c> searches the number, the site and the customer name.
/// <c>Sort</c> is <c>newest</c> (the default), <c>due</c> (soonest first) or <c>amount</c> (highest first). <c>ProjectId</c> keeps the orders of one contract project (spec 20).
/// </summary>
public sealed record OrderFilter(
    string? Status,
    bool? Active,
    string? Pay,
    int? Stage,
    Guid? CustomerId,
    int? DueWithinDays,
    DateOnly? From,
    DateOnly? To,
    string? Q,
    string? Sort,
    Guid? ProjectId = null)
{
    public static readonly IReadOnlyList<string> Statuses = ["all", "pending", "in-progress", "completed", "cancelled", "overdue"];

    public static readonly IReadOnlyList<string> PayStates = ["unpaid", "partial", "paid"];

    public static readonly IReadOnlyList<string> SortFields = ["newest", "due", "amount"];
}
