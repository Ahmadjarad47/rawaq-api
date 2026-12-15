using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetPublicMediaContent;

/// <summary>
/// R12 (spec 28): one file of a live media row of an active product, anonymous. <paramref name="Hash8"/> must be exactly the first 8 (lower-case hex) characters of the row's hash. Every
/// other case (unknown row or variant, a variant of the other kind, a wrong hash, a deleted row, an inactive product) is the same <c>Media.NotFound</c>.
/// </summary>
public sealed record GetPublicMediaContentQuery(Guid Id, string Hash8, string Variant) : IQuery<MediaContent>;
