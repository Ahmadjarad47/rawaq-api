namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdatePlanning;

/// <summary>Delivery-date planning numbers; see rules R1 of part 12.</summary>
public sealed record UpdatePlanningRequest(
    decimal EfficiencyPct,
    int SetupMinutesPerOrder,
    decimal WaitHours,
    decimal ReworkPct,
    int DeliveryDays,
    int BigOrderDoors,
    int BigOrderDeliveryDays,
    int MinLeadDays,
    int DefaultSupplierLeadDays);
