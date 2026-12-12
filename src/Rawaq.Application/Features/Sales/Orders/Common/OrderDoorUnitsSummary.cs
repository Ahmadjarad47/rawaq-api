namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The after-sales summary an order shows (part 19): how many door units it has, when the last warranty ends (null with no doors) and how many service tickets are open or scheduled.</summary>
public sealed record OrderDoorUnitsSummary(int Count, DateOnly? WarrantyEndsOn, int OpenTickets);
