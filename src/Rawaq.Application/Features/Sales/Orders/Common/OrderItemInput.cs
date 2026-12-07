namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// One line of a create or edit request. <c>Id</c> is set for an existing line (R6) and missing for a new one. <c>Qty</c> is read as a number so
/// a fractional one gets an Arabic field error instead of a malformed body; it must be a whole number from 1 to 10000.
/// </summary>
public sealed record OrderItemInput(Guid? Id, Guid ProductId, decimal Qty, decimal UnitPrice, string? Color, int? Width, int? Height);
