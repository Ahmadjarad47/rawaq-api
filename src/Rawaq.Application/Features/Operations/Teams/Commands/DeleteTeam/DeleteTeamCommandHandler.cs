using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Usage;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.DeleteTeam;

internal sealed class DeleteTeamCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IEnumerable<IUsageCounter<Team>> counters) : ICommandHandler<DeleteTeamCommand>
{
    public async ValueTask<Result> Handle(DeleteTeamCommand command, CancellationToken cancellationToken)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken);
        if (team is null)
        {
            return TeamErrors.NotFound;
        }

        if (!team.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var usage = await UsageCollector.CollectAsync(counters, team, cancellationToken);
        if (usage.Count > 0)
        {
            return TeamErrors.InUse(usage);
        }

        db.Teams.Remove(team);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
