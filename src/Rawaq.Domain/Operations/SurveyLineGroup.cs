namespace Rawaq.Domain.Operations;

/// <summary>
/// The openings that become one quote line (spec 21 R11): the same product, colour, size and accessory set. The direction and the wall depth do not change the price, so they stay on the
/// openings. <paramref name="AccessoryCodes"/> is null for "the default accessories", otherwise the sorted distinct codes.
/// </summary>
public sealed record SurveyLineGroup(
    Guid ProductId,
    string Color,
    int Width,
    int Height,
    IReadOnlyList<string>? AccessoryCodes,
    int Qty,
    IReadOnlyList<SurveyOpening> Openings);
