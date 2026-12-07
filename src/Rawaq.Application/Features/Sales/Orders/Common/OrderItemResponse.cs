namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>A line of an order with the names of its product.</summary>
public sealed record OrderItemResponse(
    Guid Id,
    int LineNo,
    Guid ProductId,
    string ProductName,
    string ProductNameEn,
    string? Color,
    int? Width,
    int? Height,
    int Qty,
    decimal UnitPrice,
    decimal LineTotal);
