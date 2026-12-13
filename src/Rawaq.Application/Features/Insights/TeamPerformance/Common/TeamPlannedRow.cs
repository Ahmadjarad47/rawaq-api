namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>The grouped read of the jobs a team was given in the period (by their first day).</summary>
internal sealed class TeamPlannedRow
{
    public Guid TeamId { get; set; }

    public long Planned { get; set; }

    public long Rescheduled { get; set; }

    public long Failed { get; set; }

    public long FailEvents { get; set; }
}
