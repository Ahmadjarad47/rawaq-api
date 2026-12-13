namespace Rawaq.Domain.MasterData;

/// <summary>The after-sales settings (part 19): the warranty months of a door whose family has none, and the months between maintenance reminders (0 switches the reminders off).</summary>
public sealed record AftersalesSettings(int WarrantyDefaultMonths, int MaintenanceIntervalMonths)
{
    public const int MaxWarrantyMonths = 120;
    public const int MaxMaintenanceIntervalMonths = 60;

    /// <summary>The owner's decision: 12 months for every family until the real numbers come.</summary>
    public static AftersalesSettings Defaults { get; } = new(12, 12);
}
