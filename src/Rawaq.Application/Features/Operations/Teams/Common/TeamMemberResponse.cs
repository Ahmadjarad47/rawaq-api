namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>Part 16: one member of a team with the user account linked to it (null for a person without one) and that user's names.</summary>
public sealed record TeamMemberResponse(int Position, string Name, Guid? UserId, string? UserName, string? UserNameEn);
