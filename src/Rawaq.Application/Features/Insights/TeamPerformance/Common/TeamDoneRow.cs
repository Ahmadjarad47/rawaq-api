namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>The grouped read of the done jobs of a team (the columns are aliased as these names).</summary>
internal sealed class TeamDoneRow
{
    public Guid TeamId { get; set; }

    public long Done { get; set; }

    public long OnTime { get; set; }
}
