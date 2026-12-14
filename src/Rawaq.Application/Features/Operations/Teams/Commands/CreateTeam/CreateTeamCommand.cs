using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.CreateTeam;

/// <summary>
/// R13 and spec 16 R1 to R4: a new team: name (80), kind (<c>delivery</c> or <c>installation</c>), the jobs a day it takes (1 to 20, 4 when absent) and at least one member (a name, up to 20, each optionally
/// linked to a user account; a linked member with no name takes the user's). <c>Active</c> defaults to true.
/// </summary>
public sealed record CreateTeamCommand(string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<TeamMemberDraft>? Members, bool? Active, int? Capacity = null) : ICommand<TeamResponse>;
