using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Abstractions.Files;

/// <summary>One encoded file of a <see cref="CatalogPhoto"/>; its content type comes from <c>MediaVariants.ContentType(Variant)</c>.</summary>
public sealed record CatalogVariant(MediaVariant Variant, byte[] Content);
