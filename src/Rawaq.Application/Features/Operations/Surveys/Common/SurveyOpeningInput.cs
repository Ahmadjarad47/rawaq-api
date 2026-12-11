using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>
/// One opening of a survey request (spec 21 section 5): the room, the size in centimetres, the wall depth, the way it opens, the suggested product and colour, the accessories (null = the defaults,
/// an empty list = none), the quantity and a note. <c>ClientId</c> is the id the device gave the opening; a replace (R7) matches an existing opening by it.
/// </summary>
public sealed record SurveyOpeningInput(
    Guid? ClientId,
    string? Label,
    int Width,
    int Height,
    int? WallDepth,
    OpeningDirection? Direction,
    Guid? ProductId,
    string? Color,
    IReadOnlyList<string>? AccessoryCodes,
    int Qty,
    string? Notes);
