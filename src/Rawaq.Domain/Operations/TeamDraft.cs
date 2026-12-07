namespace Rawaq.Domain.Operations;

/// <summary>What a client sends for a team: the names, the kind, the members (free text, not users) and whether it takes jobs.</summary>
public sealed record TeamDraft(string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<string>? Members, bool Active);
