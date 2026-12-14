namespace Rawaq.Domain.Catalog.Media;

/// <summary>What a product media row is (spec 28 section 2.1): a photo or the 3D model. Kebab-case in the API and the database (<c>photo</c>, <c>model</c>).</summary>
public enum MediaKind
{
    Photo,
    Model,
}
