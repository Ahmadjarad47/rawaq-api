using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetTeams;

internal sealed class GetTeamsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetTeamsQuery, IReadOnlyList<TeamResponse>>
{
    public async ValueTask<Result<IReadOnlyList<TeamResponse>>> Handle(GetTeamsQuery query, CancellationToken cancellationToken)
    {
        var teams = db.Teams.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Kind))
        {
            var kind = Enum.GetValues<TeamKind>().Single(k => string.Equals(k.ToString(), query.Kind, StringComparison.OrdinalIgnoreCase));
            teams = teams.Where(t => t.Kind == kind);
        }

        if (query.Active is { } active)
        {
            teams = teams.Where(t => t.Active == active);
        }

        // A handful of teams with at most 20 members each: one join is the cheapest read.
        var rows = await teams.Include(t => t.Members).OrderBy(t => t.Kind).ThenBy(t => t.Name).ThenBy(t => t.Id).ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<TeamResponse>>([.. rows.Select(TeamResponse.From)]);
    }
}
