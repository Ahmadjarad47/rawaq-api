namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateAftersales;

/// <summary>After-sales settings (part 19): the default warranty months (0 to 120) and the months between maintenance reminders (0 to 60, 0 is off).</summary>
public sealed record UpdateAftersalesRequest(int WarrantyDefaultMonths, int MaintenanceIntervalMonths);
