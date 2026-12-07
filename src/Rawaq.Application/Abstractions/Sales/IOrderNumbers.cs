namespace Rawaq.Application.Abstractions.Sales;

/// <summary>
/// R1: the human number of a new order, <c>ORD-YYYY-NNNNN</c>, from <c>numbering.counters(scope = order, year)</c>. The year is the year of the order date
/// (the business date), so the sequence restarts every year. Must run inside the creating transaction (a rollback gives the number back).
/// </summary>
public interface IOrderNumbers
{
    Task<string> NextAsync(DateOnly orderDate, CancellationToken cancellationToken);
}
