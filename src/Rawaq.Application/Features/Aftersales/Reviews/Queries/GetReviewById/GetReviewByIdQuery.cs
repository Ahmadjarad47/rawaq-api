using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Reviews.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewById;

/// <summary>One review with its private link and its version (the ETag). Not cached: it follows the writes of the office.</summary>
public sealed record GetReviewByIdQuery(Guid Id) : IQuery<ReviewResponse>;
