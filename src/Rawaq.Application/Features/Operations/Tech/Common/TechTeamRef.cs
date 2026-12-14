namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>The team of a job or a visit with its members.</summary>
public sealed record TechTeamRef(Guid Id, string Name, string? NameEn, IReadOnlyList<string> Members);
