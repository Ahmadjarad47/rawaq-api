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
        var created = Team.Create(new TeamDraft(command.Name, command.NameEn, command.Kind, command.Members, command.Active ?? true));
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Teams.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return TeamResponse.From(created.Value);
    }
}
