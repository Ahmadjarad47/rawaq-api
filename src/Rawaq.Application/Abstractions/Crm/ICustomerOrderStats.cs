namespace Rawaq.Application.Abstractions.Crm;

/// <summary>
/// The customer statistics provider (a provider, not a guard). It is a query over the same context so the customer list can join it and
/// sort by the totals in SQL. Until the orders part (06) the registered one answers zeros; 06 replaces it with a <c>GROUP BY</c> on
/// <c>sales.orders</c>. A customer without orders may be absent from the result (the list uses a left join).
/// </summary>
public interface ICustomerOrderStats
{
    IQueryable<CustomerOrderTotals> Totals();
}
