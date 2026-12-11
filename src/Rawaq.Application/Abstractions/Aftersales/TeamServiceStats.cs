namespace Rawaq.Application.Abstractions.Aftersales;

/// <summary>
/// One team's after-sales numbers for a period (spec 19 section 2.5): <see cref="InstalledUnits"/> are the door units the team installed in the period, <see cref="Tickets"/> the service tickets (not cancelled)
/// created in the period on doors that team installed, and <see cref="InWarrantyTickets"/> the part of them that were in warranty.
/// </summary>
public sealed record TeamServiceStats(Guid TeamId, int InstalledUnits, int Tickets, int InWarrantyTickets);
