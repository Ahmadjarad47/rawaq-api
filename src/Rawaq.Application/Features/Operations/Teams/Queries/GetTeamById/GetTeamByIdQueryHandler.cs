using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetTeamById;

internal sealed class GetTeamByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetTeamByIdQuery, TeamResponse>
{
    public async ValueTask<Result<TeamResponse>> Handle(GetTeamByIdQuery query, CancellationToken cancellationToken)
    {
        var team = await db.Teams.AsNoTracking().Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == query.Id, cancellationToken);
        return team is null ? TeamErrors.NotFound : await TeamReader.ToResponseAsync(db, team, cancellationToken);
    }
}
