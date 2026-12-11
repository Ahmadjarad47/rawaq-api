namespace Rawaq.Domain.Operations;

/// <summary>
/// One opening of a survey as sent by the client. <paramref name="AccessoryCodes"/> null means "the default accessories" and an empty list means "none" (spec 05 R8);
/// <paramref name="ClientId"/> is what a replace (R7) matches an existing opening by.
/// </summary>
public sealed record SurveyOpeningDraft(
    Guid? ClientId,
    string? Label,
    int Width,
    int Height,
    int? WallDepth,
    OpeningDirection Direction,
    Guid? ProductId,
    string? Color,
    IReadOnlyList<string>? AccessoryCodes,
    int Qty,
    string? Notes);
