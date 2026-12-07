using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Commands.CreateTeam;

/// <summary>R13: a new team: name (80), kind (<c>delivery</c> or <c>installation</c>) and at least one member (free-text names, up to 20). <c>Active</c> defaults to true.</summary>
public sealed record CreateTeamCommand(string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<string>? Members, bool? Active) : ICommand<TeamResponse>;
