namespace Rawaq.Domain.Sales;

/// <summary>
/// What a project adds up from its orders (spec 20 R10, never stored): the cancelled orders are left out of every figure. <c>Invoiced</c> is the total of the
/// orders that have an invoice number, the retention is a percentage of it. <c>OpenOrders</c> counts the orders that are neither completed nor cancelled.
/// </summary>
public sealed record ProjectTotals(int OrdersCount, decimal Total, decimal Invoiced, decimal Paid, int OpenOrders)
{
    public static readonly ProjectTotals Empty = new(0, 0m, 0m, 0m, 0);

    public decimal Due => Total - Paid;
}
