using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Queries.GetMediaContent;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetPublicCover;

/// <summary>
/// R12b (spec 28): the JPEG 1600 of the current cover of an active product, by slug, anonymous (the stable share image of the prerendered door pages). No cover, a cover whose colour is
/// no longer on the product (R14), an inactive or unknown product: <c>Media.NotFound</c>.
/// </summary>
public sealed record GetPublicCoverQuery(string Slug) : IQuery<MediaContent>;
