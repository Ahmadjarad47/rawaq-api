namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>The 3D model of a product (spec 28 section 5): the public URL of the GLB, its size in bytes and the material that takes the chosen colour.</summary>
public sealed record PublicModel(string Src, long Size, string? TintMaterial);
