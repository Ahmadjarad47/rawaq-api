using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;

/// <summary>
/// R13 (spec 28): one file of a live media row for the dashboard, any signed-in user, even for an inactive product. <paramref name="Variant"/> is the file name (<c>480.webp</c>,
/// <c>960.webp</c>, <c>1600.webp</c>, <c>1600.jpg</c> or <c>model.glb</c>); any other name, a variant of the other kind, a row of another product or a deleted row is <c>Media.NotFound</c>.
/// </summary>
public sealed record GetMediaContentQuery(Guid ProductId, Guid MediaId, string Variant) : IQuery<MediaContent>;
