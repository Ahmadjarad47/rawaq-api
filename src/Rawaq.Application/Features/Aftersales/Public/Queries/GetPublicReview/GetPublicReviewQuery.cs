using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Public.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReview;

/// <summary>R4 (spec 25): the public page of the review that owns <c>Token</c>. An unknown token and a review whose link was not sent yet (pending) answer the same <c>Review.NotFound</c>. Never cached.</summary>
public sealed record GetPublicReviewQuery(string Token) : IQuery<PublicReviewResponse>;
