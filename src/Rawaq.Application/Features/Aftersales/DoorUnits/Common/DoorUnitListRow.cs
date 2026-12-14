namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>What the list query reads in one statement; the warranty flag needs today, so the handler turns it into a <see cref="DoorUnitListItem"/>.</summary>
internal sealed record DoorUnitListRow(
    Guid Id,
    string Code,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    string ProductName,
    string ProductNameEn,
    DateOnly InstalledOn,
    DateOnly WarrantyEndsOn,
    DateOnly? NextMaintenanceOn,
    int OpenTickets,
    bool Active);
