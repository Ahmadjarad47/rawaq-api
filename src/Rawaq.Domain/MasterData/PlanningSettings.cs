namespace Rawaq.Domain.MasterData;

/// <summary>
/// Delivery-date planning numbers (part 12): efficiency, per-order set-up, waiting, rework, delivery, the big-order rule and the supplier lead default.
/// </summary>
public sealed record PlanningSettings(
    decimal EfficiencyPct,
    int SetupMinutesPerOrder,
    decimal WaitHours,
    decimal ReworkPct,
    int DeliveryDays,
    int BigOrderDoors,
    int BigOrderDeliveryDays,
    int MinLeadDays,
    int DefaultSupplierLeadDays)
{
    /// <summary>The values the engine used as constants before part 12 (so no estimate changes).</summary>
    public static PlanningSettings Defaults { get; } = new(100m, 0, 0m, 0m, 1, 30, 2, 0, 5);
}
