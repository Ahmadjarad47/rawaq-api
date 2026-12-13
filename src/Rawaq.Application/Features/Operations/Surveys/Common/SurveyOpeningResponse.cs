using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>An opening as the API shows it. <c>OutOfRange</c> is true when the size is outside the limits of the settings (a warning in a draft, a refusal at the submit, R8).</summary>
public sealed record SurveyOpeningResponse(
    Guid Id,
    Guid? ClientId,
    int Position,
    string Label,
    int Width,
    int Height,
    int? WallDepth,
    OpeningDirection Direction,
    Guid? ProductId,
    string? ProductName,
    string? ProductNameEn,
    string? Color,
    IReadOnlyList<string>? AccessoryCodes,
    int Qty,
    string? Notes,
    bool OutOfRange);
