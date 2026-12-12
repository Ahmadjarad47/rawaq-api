namespace Rawaq.Domain.Aftersales;

/// <summary>
/// What is known about one physical door when an order reaches the Installed stage (spec 19 R1 to R3): the snapshot of the order line, the install day and team, and the warranty and maintenance
/// months already worked out from the family lookup and the settings. <see cref="OrderNo"/> only builds the human code.
/// </summary>
public sealed record DoorUnitDraft(
    Guid OrderId,
    string OrderNo,
    int LineNo,
    int UnitNo,
    Guid ProductId,
    string ProductNameAr,
    string ProductNameEn,
    string Family,
    string? Color,
    int? Width,
    int? Height,
    DateOnly InstalledOn,
    Guid? InstalledByTeamId,
    int WarrantyMonths,
    int MaintenanceIntervalMonths);
