using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.UpdateTeam;

internal sealed class UpdateTeamCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock, IUserContext user) : ICommandHandler<UpdateTeamCommand, TeamResponse>
{
    public async ValueTask<Result<TeamResponse>> Handle(UpdateTeamCommand command, CancellationToken cancellationToken)
    {
        var team = await db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken);
        if (team is null)
        {
            return TeamErrors.NotFound;
        }

        if (!team.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (command.Kind is { } kind && kind != team.Kind && await db.Jobs.AnyAsync(j => j.TeamId == team.Id, cancellationToken))
        {
            return TeamErrors.KindLocked;
        }

        var (members, unknownUser) = await TeamReader.ResolveMembersAsync(db, command.Members, cancellationToken);
        var draft = new TeamDraft(command.Name, command.NameEn, command.Kind, members, command.Active ?? team.Active, command.Capacity);
        if (Team.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (unknownUser)
        {
            return TeamErrors.UserNotFound;
        }

        if (team.Update(draft, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await TeamReader.ToResponseAsync(db, team, cancellationToken);
    }
}
