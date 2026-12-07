using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.UpdateTeam;

/// <summary>R13: replaces the name, kind, members (all of them) and active flag of a team (If-Match). A team that has jobs keeps its kind (<c>Team.KindLocked</c>, the jobs carry it).</summary>
public sealed record UpdateTeamCommand(Guid Id, string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<string>? Members, bool? Active, uint ExpectedVersion) : ICommand<TeamResponse>;
