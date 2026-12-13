namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27: one line of the door summary (the model, its catalog type and family for the delivery estimate, the colour, the size and the quantity). No price.</summary>
public sealed record PublicTrackingLine(Guid ProductId, string? Slug, string NameAr, string NameEn, string Type, string Family, string? Color, int? Width, int? Height, int Qty);
