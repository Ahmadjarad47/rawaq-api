namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>
/// One door unit for the admin: the snapshot of its product, the install day and team, the warranty and maintenance dates, the customer of its order, the public URL of its page (the QR code carries it) and its recent
/// service tickets. <c>Version</c> is the ETag.
/// </summary>
public sealed record DoorUnitResponse(
    Guid Id,
    string Code,
    Guid OrderId,
    string OrderNo,
    Guid CustomerId,
    string CustomerName,
    string? CustomerPhone,
    int LineNo,
    int UnitNo,
    Guid ProductId,
    string ProductName,
    string ProductNameEn,
    string Family,
    string? Color,
    int? Width,
    int? Height,
    DateOnly InstalledOn,
    Guid? InstalledByTeamId,
    string? InstalledByTeamName,
    int WarrantyMonths,
    DateOnly WarrantyEndsOn,
    bool WarrantyActive,
    int WarrantyDaysLeft,
    DateOnly? NextMaintenanceOn,
    int MaintenanceCycles,
    bool Active,
    string? InactiveReason,
    DateTimeOffset? InactiveSince,
    string PublicUrl,
    IReadOnlyList<DoorUnitTicketRef> Tickets,
    uint Version);
