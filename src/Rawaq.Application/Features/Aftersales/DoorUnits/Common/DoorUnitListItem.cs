namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>A row of the door unit list: the unit, its order and customer, the product, the warranty and the live tickets.</summary>
public sealed record DoorUnitListItem(
    Guid Id,
    string Code,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    string ProductName,
    string ProductNameEn,
    DateOnly InstalledOn,
    DateOnly WarrantyEndsOn,
    bool WarrantyActive,
    DateOnly? NextMaintenanceOn,
    int OpenTickets);
