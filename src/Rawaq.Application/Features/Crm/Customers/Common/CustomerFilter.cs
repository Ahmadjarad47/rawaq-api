namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>
/// The filters of the customer list. <c>Status</c> is <c>active</c>, <c>inactive</c> or <c>all</c> (the default). <c>Sort</c> is <c>name</c>
/// (the default), <c>created</c>, <c>orders</c>, <c>total</c> or <c>outstanding</c>, with <c>-</c> in front for descending.
/// </summary>
public sealed record CustomerFilter(string? Q, string? Type, string? Status, string? Sort)
{
    public static readonly IReadOnlyList<string> SortFields = ["name", "created", "orders", "total", "outstanding"];

    public static readonly IReadOnlyList<string> Statuses = ["active", "inactive", "all"];
}
