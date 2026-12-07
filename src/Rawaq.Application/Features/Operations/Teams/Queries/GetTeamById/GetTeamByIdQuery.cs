using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetTeamById;

/// <summary>One team with its members and its version (the ETag).</summary>
public sealed record GetTeamByIdQuery(Guid Id) : IQuery<TeamResponse>;
