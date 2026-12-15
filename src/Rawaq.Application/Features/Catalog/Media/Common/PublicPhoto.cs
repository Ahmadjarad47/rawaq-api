namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>A photo as the site and the product responses show it (spec 28 section 5): its colour (null = every colour), the text, the size of the main file and the public URLs.</summary>
public sealed record PublicPhoto(Guid Id, string? Color, LocalizedAlt Alt, int Width, int Height, PublicPhotoSrc Src);
