namespace Rawaq.Domain.Operations;

/// <summary>One member of a team as a client sends it (part 16): a free-text name and, optionally, the user account that is this person (part 17 shows a technician the jobs of their teams).</summary>
public sealed record TeamMemberDraft(string? Name, Guid? UserId);
