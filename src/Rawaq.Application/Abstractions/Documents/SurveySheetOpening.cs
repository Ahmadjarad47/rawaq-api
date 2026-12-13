using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>A row of the survey sheet table (spec 21 section 6): the product and the colour are already in the document language. <c>OutOfRange</c> gets the orange frame and the mark.</summary>
public sealed record SurveySheetOpening(
    int No,
    string Room,
    int Width,
    int Height,
    int? WallDepth,
    OpeningDirection Direction,
    string? Product,
    string? Color,
    int Qty,
    string? Notes,
    bool OutOfRange);
