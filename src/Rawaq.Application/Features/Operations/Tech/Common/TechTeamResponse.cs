using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>A team of the technician (spec 17 section 5): the names, the kind and the member names in order.</summary>
public sealed record TechTeamResponse(Guid Id, string Name, string? NameEn, TeamKind Kind, IReadOnlyList<string> Members);
