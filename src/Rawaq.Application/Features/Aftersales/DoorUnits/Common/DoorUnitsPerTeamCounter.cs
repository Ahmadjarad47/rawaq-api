using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>Source <c>door-units</c> for a team delete (spec 19 S19.22): the door units the team installed (index <c>ix_door_units_team_installed</c>).</summary>
internal sealed class DoorUnitsPerTeamCounter(IApplicationDbContext db) : IUsageCounter<Team>
{
    public string Source => "door-units";

    public Task<int> CountAsync(Team target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.DoorUnits.CountAsync(u => u.InstalledByTeamId == id, cancellationToken);
    }
}
