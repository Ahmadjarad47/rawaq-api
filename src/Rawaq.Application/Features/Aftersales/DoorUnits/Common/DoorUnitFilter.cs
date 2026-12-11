namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>The filters of the door unit list: one order, a free text (the unit code, the customer name or phone), <c>Warranty</c> <c>active</c> or <c>expired</c> (the default is both) and the team that installed it.</summary>
public sealed record DoorUnitFilter(Guid? OrderId, string? Q, string? Warranty, Guid? TeamId)
{
    public static readonly IReadOnlyList<string> WarrantyStates = ["active", "expired"];
}
