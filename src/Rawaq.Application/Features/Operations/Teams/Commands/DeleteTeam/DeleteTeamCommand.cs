using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Teams.Commands.DeleteTeam;

/// <summary>R13: deletes a team that has no jobs (If-Match). A team with jobs is refused with <c>Team.InUse</c> and <c>usage[{source:"jobs", n}]</c>: stop it instead.</summary>
public sealed record DeleteTeamCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
