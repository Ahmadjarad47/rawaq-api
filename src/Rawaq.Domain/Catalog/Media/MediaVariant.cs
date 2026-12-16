namespace Rawaq.Domain.Catalog.Media;

/// <summary>One stored file of a media row (spec 28 section 2.2): the three WebP widths and the JPEG fallback of a photo, or the GLB of a model.</summary>
public enum MediaVariant
{
    W480,
    W960,
    W1600,
    Jpg1600,
    Model,
}
