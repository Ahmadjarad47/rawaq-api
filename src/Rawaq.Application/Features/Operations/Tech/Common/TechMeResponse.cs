namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary><c>GET /tech/me</c> (spec 17 R1, R2): the user, the business day, the active teams the user works in (empty when none), what the user may do and the signature settings.</summary>
public sealed record TechMeResponse(
    Guid Id,
    string Name,
    string? NameEn,
    string Email,
    DateOnly Today,
    IReadOnlyList<TechTeamResponse> Teams,
    TechCan Can,
    TechSignatureRules Signature);
