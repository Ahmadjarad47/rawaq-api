namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>The product of a door on the public page: both names, the family code and the catalog slug (for the picture).</summary>
public sealed record PublicDoorProduct(string NameAr, string NameEn, string Family, string? Slug);
