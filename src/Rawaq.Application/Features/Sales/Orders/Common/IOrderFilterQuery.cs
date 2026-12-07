namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>A query that carries the order list filter (the list and the export), so one validator serves both.</summary>
public interface IOrderFilterQuery
{
    OrderFilter Filter { get; }
}
