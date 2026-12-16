using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Media.Queries.GetProductMedia;

/// <summary>Section 5 (spec 28): the live media of a product for the dashboard, the cover first and then by sort order. Any signed-in user, even for an inactive product.</summary>
public sealed record GetProductMediaQuery(Guid ProductId) : IQuery<MediaListResponse>;
