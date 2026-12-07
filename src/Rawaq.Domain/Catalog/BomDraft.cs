namespace Rawaq.Domain.Catalog;

/// <summary>Minutes per door for each of the four manufacturing stages.</summary>
public sealed record ProcessMinutes(decimal Cutting, decimal Assembly, decimal Finishing, decimal Packing)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public decimal Total => Cutting + Assembly + Finishing + Packing;
}

/// <summary>
/// One line a client sends: a stock item, its quantity per finished door and the waste percentage. <c>Color</c> (a colour of the product) limits the line to that colour, null = every colour;
/// <c>ScalesWithArea</c> says the quantity grows with the door area relative to the reference size (sheet materials).
/// </summary>
public sealed record BomLineDraft(Guid ItemId, decimal QtyPerDoor, decimal WastePct, string? Color = null, bool ScalesWithArea = false);

/// <summary>What a client sends for a bill of materials: the lines (their order is the line number) and the process minutes.</summary>
public sealed record BomDraft(IReadOnlyList<BomLineDraft> Lines, ProcessMinutes ProcessMinutes);
