namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a door correction: the install day, the warranty months and the next maintenance day (null switches the reminder off).</summary>
public sealed record UpdateDoorUnitRequest(DateOnly? InstalledOn, int? WarrantyMonths, DateOnly? NextMaintenanceOn);
