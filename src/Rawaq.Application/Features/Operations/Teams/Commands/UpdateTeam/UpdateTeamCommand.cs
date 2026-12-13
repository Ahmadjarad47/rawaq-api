using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.UpdateTeam;

/// <summary>
/// R13 and spec 16 R1 to R4, R17: replaces the name, kind, members (all of them, with their user links) and active flag of a team (If-Match); <c>Capacity</c> null keeps the current one. A team that has
/// jobs keeps its kind (<c>Team.KindLocked</c>, the jobs carry it).
/// </summary>
public sealed record UpdateTeamCommand(Guid Id, string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<TeamMemberDraft>? Members, bool? Active, uint ExpectedVersion, int? Capacity = null) : ICommand<TeamResponse>;
