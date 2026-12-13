namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>Part 16 R16: a user that a team member can be linked to, with the role and the teams that already hold the user.</summary>
public sealed record LinkableUserResponse(Guid Id, string Name, string NameEn, string Email, string RoleName, string RoleNameEn, IReadOnlyList<LinkedTeamResponse> Teams);
