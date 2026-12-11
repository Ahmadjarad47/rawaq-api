namespace Rawaq.Domain.Operations;

/// <summary>
/// One measured opening of a survey (<c>operations.survey_openings</c>, spec 21 section 2.2): the room, the size in centimetres, the wall depth, the way it opens, the suggested product and colour.
/// The product has a foreign key (RESTRICT), so a product that a survey uses cannot be deleted.
/// </summary>
public sealed class SurveyOpening
{
    public const int LabelMaxLength = 60;
    public const int NotesMaxLength = 200;
    public const int ColorMaxLength = 40;
    public const int MinSize = 30;
    public const int MaxSize = 1000;
    public const int MinWallDepth = 5;
    public const int MaxWallDepth = 80;
    public const int MinQty = 1;
    public const int MaxQty = 50;

    internal SurveyOpening(Guid surveyId, int position, SurveyOpeningDraft d)
    {
        Id = Guid.CreateVersion7();
        SurveyId = surveyId;
        ClientId = d.ClientId;
        Assign(position, d);
    }

    private SurveyOpening()
    {
    }

    public Guid Id { get; private set; }

    public Guid SurveyId { get; private set; }

    /// <summary>The id the device gave the opening (offline sync): a replace (R7) matches by it.</summary>
    public Guid? ClientId { get; private set; }

    /// <summary>1 to 100, the order on the sheet.</summary>
    public short Position { get; private set; }

    public string Label { get; private set; } = string.Empty;

    public short Width { get; private set; }

    public short Height { get; private set; }

    public short? WallDepth { get; private set; }

    public OpeningDirection Direction { get; private set; }

    public Guid? ProductId { get; private set; }

    public string? Color { get; private set; }

    /// <summary>Null means the default accessories (spec 05 R8), an empty array none.</summary>
    public string[]? AccessoryCodes { get; private set; }

    public short Qty { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>R5: the shape of one opening (the room, the size, the wall, the way it opens, the quantity and the note).</summary>
    public static bool IsValid(SurveyOpeningDraft d) =>
        d.Label?.Trim().Length is > 0 and <= LabelMaxLength
        && d.Width is >= MinSize and <= MaxSize
        && d.Height is >= MinSize and <= MaxSize
        && (d.WallDepth is null || d.WallDepth is >= MinWallDepth and <= MaxWallDepth)
        && Enum.IsDefined(d.Direction)
        && d.Qty is >= MinQty and <= MaxQty
        && (d.Notes?.Trim().Length ?? 0) <= NotesMaxLength
        && (d.Color?.Trim().Length ?? 0) <= ColorMaxLength
        && (d.AccessoryCodes is null || d.AccessoryCodes.All(c => !string.IsNullOrWhiteSpace(c) && c.Trim().Length <= ColorMaxLength));

    /// <summary>R8: the size is inside the limits of the settings (the same rule as a public quote).</summary>
    public bool IsOutOfRange(Rawaq.Domain.MasterData.SizeLimits limits) =>
        Width < limits.MinW || Width > limits.MaxW || Height < limits.MinH || Height > limits.MaxH;

    internal void Assign(int position, SurveyOpeningDraft d)
    {
        Position = (short)position;
        Label = d.Label!.Trim();
        Width = (short)d.Width;
        Height = (short)d.Height;
        WallDepth = d.WallDepth is { } wall ? (short)wall : null;
        Direction = d.Direction;
        ProductId = d.ProductId == Guid.Empty ? null : d.ProductId;
        Color = string.IsNullOrWhiteSpace(d.Color) ? null : d.Color.Trim();
        AccessoryCodes = d.AccessoryCodes is null ? null : [.. d.AccessoryCodes.Select(c => c.Trim()).Distinct(StringComparer.Ordinal)];
        Qty = (short)d.Qty;
        Notes = string.IsNullOrWhiteSpace(d.Notes) ? null : d.Notes.Trim();
    }
}
