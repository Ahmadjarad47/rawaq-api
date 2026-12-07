using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog;

/// <summary>
/// The bill of materials of a product (<c>catalog.boms</c>, 1:1 with the product, keyed by the product id): the process minutes per door
/// and the material lines. Saving replaces the lines as a whole; the lines are child rows, so a change touches the BOM (ETag, audit, events).
/// A BOM may exist for an inactive product (R15).
/// </summary>
public sealed class Bom : AuditableEntity
{
    public const int MaxLines = 100;
    public const decimal MaxMinutes = 9999m;
    public const int ColorMaxLength = 40;
    public const decimal MaxQty = 99_999_999.9999m;

    private readonly List<BomLine> _lines = [];

    private Bom()
    {
    }

    private Bom(Guid productId)
        : base(productId)
    {
    }

    /// <summary>The product this BOM belongs to (the same value as <see cref="Entity.Id"/>).</summary>
    public Guid ProductId => Id;

    public decimal CuttingMin { get; private set; }

    public decimal AssemblyMin { get; private set; }

    public decimal FinishingMin { get; private set; }

    public decimal PackingMin { get; private set; }

    public IReadOnlyCollection<BomLine> Lines => _lines;

    public ProcessMinutes ProcessMinutes => new(CuttingMin, AssemblyMin, FinishingMin, PackingMin);

    /// <summary>R11 and R12 (and R3 of part 12): every line has an item, a quantity above zero, waste 0 to 100, no (item, colour) pair twice, at most 100 lines; minutes 0 to 9999.</summary>
    public static Result Validate(BomDraft draft)
    {
        var lines = draft.Lines ?? [];
        if (lines.Count > MaxLines)
        {
            return BomErrors.TooManyLines;
        }

        foreach (var line in lines)
        {
            if (line.ItemId == Guid.Empty)
            {
                return BomErrors.LineItemRequired;
            }

            if (line.QtyPerDoor <= 0 || line.QtyPerDoor > MaxQty || decimal.Round(line.QtyPerDoor, 4) != line.QtyPerDoor)
            {
                return BomErrors.QtyInvalid;
            }

            if (line.WastePct is < 0 or > 100 || decimal.Round(line.WastePct, 2) != line.WastePct)
            {
                return BomErrors.WasteInvalid;
            }

            if (line.Color is not null && line.Color.Trim().Length > ColorMaxLength)
            {
                return BomErrors.ColorInvalid;
            }
        }

        if (lines.Select(l => (l.ItemId, Color: NormalizeColor(l.Color))).Distinct().Count() != lines.Count)
        {
            return BomErrors.DuplicateItem;
        }

        var minutes = draft.ProcessMinutes ?? new ProcessMinutes(0, 0, 0, 0);
        return new[] { minutes.Cutting, minutes.Assembly, minutes.Finishing, minutes.Packing }.Any(m => m < 0 || m > MaxMinutes || decimal.Round(m, 2) != m)
            ? BomErrors.MinutesInvalid
            : Result.Success();
    }

    public static Result<Bom> Create(Guid productId, BomDraft draft)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var bom = new Bom(productId);
        bom.SetMinutes(draft.ProcessMinutes);
        bom.ReplaceLines(draft.Lines);
        return bom;
    }

    /// <summary>R14: the minutes and the lines are replaced as a whole. The BOM is touched so its version moves even if only the lines changed.</summary>
    public Result Update(BomDraft draft, DateTimeOffset at, Guid? by)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid;
        }

        SetMinutes(draft.ProcessMinutes);
        ReplaceLines(draft.Lines);
        SetUpdated(at, by);
        return Result.Success();
    }

    /// <summary>Replaces every line (line numbers follow the order of <paramref name="lines"/>, from 1). The lines were not loaded: the caller deleted the stored ones.</summary>
    public void ReplaceLines(IReadOnlyList<BomLineDraft> lines)
    {
        _lines.Clear();
        for (var i = 0; i < lines.Count; i++)
        {
            _lines.Add(new BomLine(Id, i + 1, lines[i].ItemId, lines[i].QtyPerDoor, lines[i].WastePct, NormalizeColor(lines[i].Color), lines[i].ScalesWithArea));
        }
    }

    private static string? NormalizeColor(string? color) => string.IsNullOrWhiteSpace(color) ? null : color.Trim();

    private void SetMinutes(ProcessMinutes minutes)
    {
        CuttingMin = minutes.Cutting;
        AssemblyMin = minutes.Assembly;
        FinishingMin = minutes.Finishing;
        PackingMin = minutes.Packing;
    }
}
