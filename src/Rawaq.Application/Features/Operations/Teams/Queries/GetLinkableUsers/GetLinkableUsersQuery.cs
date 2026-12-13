using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetLinkableUsers;

/// <summary>
/// Spec 16 R16: the users a team member can be linked to (not deleted, not suspended), by name, with their role and the teams that hold them; <c>Q</c> searches the names and the e-mail. At most 50.
/// The screen of the teams needs it without <c>users.view</c>, so it shows names and e-mails only.
/// </summary>
public sealed record GetLinkableUsersQuery(string? Q) : IQuery<IReadOnlyList<LinkableUserResponse>>
{
    public const int Limit = 50;
}
