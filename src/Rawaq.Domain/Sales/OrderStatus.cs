namespace Rawaq.Domain.Sales;

/// <summary>Order state (kebab-case text in JSON and the database: <c>in-progress</c>). The stage drives it (spec 06 R9), cancelling and re-opening change it.</summary>
public enum OrderStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Cancelled = 3,
}
