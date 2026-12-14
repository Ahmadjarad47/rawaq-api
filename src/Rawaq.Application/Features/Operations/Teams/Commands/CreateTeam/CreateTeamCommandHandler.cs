using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.CreateTeam;

internal sealed class CreateTeamCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<CreateTeamCommand, TeamResponse>
{
    public async ValueTask<Result<TeamResponse>> Handle(CreateTeamCommand command, CancellationToken cancellationToken)
    {
        var (members, unknownUser) = await TeamReader.ResolveMembersAsync(db, command.Members, cancellationToken);
        var created = Team.Create(new TeamDraft(command.Name, command.NameEn, command.Kind, members, command.Active ?? true, command.Capacity));
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (unknownUser)
        {
            return TeamErrors.UserNotFound;
        }

        db.Teams.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await TeamReader.ToResponseAsync(db, created.Value, cancellationToken);
    }
}
