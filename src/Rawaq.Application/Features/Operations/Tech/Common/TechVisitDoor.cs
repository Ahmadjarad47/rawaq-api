namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>The door a service visit is about (spec 19): the code, the model and colour, the size, when it was installed and until when it is in warranty.</summary>
public sealed record TechVisitDoor(string Code, string Product, string? ProductEn, string? Color, string? ColorEn, string? Size, DateOnly InstalledOn, DateOnly WarrantyEndsOn);
