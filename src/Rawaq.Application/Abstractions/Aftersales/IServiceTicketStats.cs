namespace Rawaq.Application.Abstractions.Aftersales;

/// <summary>What part 24 (team performance) reads from after-sales (spec 19 section 2.5): one row per team that installed a door unit in the period or has a ticket on a door it installed.</summary>
public interface IServiceTicketStats
{
    /// <summary>
    /// For the business days <paramref name="from"/> to <paramref name="to"/> (inclusive, Kuwait): <c>InstalledUnits</c> = door units with <c>installed_on</c> in the range; <c>Tickets</c> = tickets created
    /// (Kuwait day) in the range on units that team installed, cancelled ones excluded; <c>InWarrantyTickets</c> = those flagged in warranty. Units with no team are not counted.
    /// </summary>
    Task<IReadOnlyList<TeamServiceStats>> ForTeamsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
