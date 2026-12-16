namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// The media of a product in a list (spec 28 section 5): the cover (null when there is none, or when its colour is no longer on the product in a public read, R14), whether there is a
/// model, and how many photos there are.
/// </summary>
public sealed record MediaSummary(PublicPhoto? Cover, bool HasModel, int PhotoCount)
{
    /// <summary>A product with no media.</summary>
    public static MediaSummary None { get; } = new(null, false, 0);
}
