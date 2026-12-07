using System.Text.Json;

namespace Rawaq.Domain.Sales;

/// <summary>
/// The rules that depend on "today" or on the money, shared by the aggregate, the list and the export (spec 06 R16): active, the derived status key
/// (<c>overdue</c>), the days late and the payment state. "Today" is always the Kuwait business date.
/// </summary>
public static class OrderRules
{
    /// <summary>R12: the rounding noise a payment may exceed the remaining amount by.</summary>
    public const decimal PaymentTolerance = 0.0005m;

    public const string Overdue = "overdue";
    public const string Unpaid = "unpaid";
    public const string Partial = "partial";
    public const string Paid = "paid";

    /// <summary>Pending or in progress: the orders that still occupy the factory.</summary>
    public static bool IsActive(OrderStatus status) => status is OrderStatus.Pending or OrderStatus.InProgress;

    public static bool IsLate(OrderStatus status, DateOnly dueDate, DateOnly today) => IsActive(status) && dueDate < today;

    /// <summary>R16: <c>overdue</c> for a late active order, otherwise the status itself (kebab-case).</summary>
    public static string StatusKey(OrderStatus status, DateOnly dueDate, DateOnly today) =>
        IsLate(status, dueDate, today) ? Overdue : StatusText(status);

    /// <summary>R16: today minus the due date for a late order, 0 for any other.</summary>
    public static int LateDays(OrderStatus status, DateOnly dueDate, DateOnly today) =>
        IsLate(status, dueDate, today) ? today.DayNumber - dueDate.DayNumber : 0;

    /// <summary>R16: <c>unpaid</c> when nothing is paid, <c>paid</c> when paid reaches the total, otherwise <c>partial</c>.</summary>
    public static string PaymentState(decimal total, decimal paid) => paid <= 0 ? Unpaid : paid >= total ? Paid : Partial;

    public static string StatusText(OrderStatus status) => JsonNamingPolicy.KebabCaseLower.ConvertName(status.ToString());
}
