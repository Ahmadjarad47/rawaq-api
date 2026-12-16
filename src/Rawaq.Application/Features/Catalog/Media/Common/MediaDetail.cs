namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// The media of one product (spec 28 section 5): the cover (null when there is none, or when its colour is no longer on the product in a public read, R14), the photos with the cover
/// first and then by sort order, and the model (null when there is none).
/// </summary>
public sealed record MediaDetail(PublicPhoto? Cover, IReadOnlyList<PublicPhoto> Photos, PublicModel? Model)
{
    /// <summary>A product with no media (a new one).</summary>
    public static MediaDetail Empty { get; } = new(null, [], null);
}
