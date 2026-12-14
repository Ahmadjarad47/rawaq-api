namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>A team a user is already a member of (part 16 R16).</summary>
public sealed record LinkedTeamResponse(Guid Id, string Name, string? NameEn);
