namespace Rawaq.Application.Abstractions.Documents;

/// <summary>One order line on the job card: the model, the colour, the size (cm), the quantity and, once the order is installed, the codes of its door units (spec 19).</summary>
public sealed record JobCardDoor(int LineNo, string Product, string? Color, string? Size, int Qty, IReadOnlyList<string> UnitCodes);
