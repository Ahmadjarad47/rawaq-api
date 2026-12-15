namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>The live media of a product, the cover first and then by sort order (at most 12 photos and one model, so not paged).</summary>
public sealed record MediaListResponse(IReadOnlyList<MediaResponse> Items);
