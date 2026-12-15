using System.Text.Json.Serialization;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>The public URLs of the four files of a photo: <c>{ "480", "960", "1600", "jpg" }</c> (spec 28 section 5).</summary>
public sealed record PublicPhotoSrc(
    [property: JsonPropertyName("480")] string W480,
    [property: JsonPropertyName("960")] string W960,
    [property: JsonPropertyName("1600")] string W1600,
    [property: JsonPropertyName("jpg")] string Jpg);
