using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary><see cref="ITechnicianTeams"/> over the member links (index <c>ix_team_members_user</c>).</summary>
internal sealed class TechnicianTeams(IApplicationDbContext db) : ITechnicianTeams
{
    public async Task<IReadOnlyList<Guid>> TeamIdsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Teams.AsNoTracking().Where(t => t.Active && t.Members.Any(m => m.UserId == userId)).OrderBy(t => t.Name).Select(t => t.Id).ToListAsync(cancellationToken);
}
