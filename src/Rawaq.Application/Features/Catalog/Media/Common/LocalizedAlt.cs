namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>The alternative text of a photo in both languages; a blank one is the product's name in that language (spec 28 section 2.1).</summary>
public sealed record LocalizedAlt(string Ar, string En);
