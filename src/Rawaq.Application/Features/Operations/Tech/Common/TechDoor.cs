namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>One order line on the job (spec 17 R4): the model and colour in both languages, the size (cm), the quantity and the door unit codes (spec 19) once installed. No prices.</summary>
public sealed record TechDoor(int LineNo, string Product, string? ProductEn, string? Color, string? ColorEn, string? Size, int Qty, IReadOnlyList<string> UnitCodes);
