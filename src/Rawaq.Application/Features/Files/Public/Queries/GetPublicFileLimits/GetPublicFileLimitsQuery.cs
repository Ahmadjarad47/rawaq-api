using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Public.Common;

namespace Rawaq.Application.Features.Files.Public.Queries.GetPublicFileLimits;

/// <summary>The public photo limits (spec 15 section 5): the limit of the settings, 10 MB, JPEG/PNG/WebP. Anonymous; the endpoint caches it publicly for a minute.</summary>
public sealed record GetPublicFileLimitsQuery : IQuery<PublicFileLimitsResponse>;
