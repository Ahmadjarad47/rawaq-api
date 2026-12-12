using Rawaq.Domain.Aftersales;

namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a moderation (spec 25 R10): <c>approve</c> or <c>hide</c>, and an internal note (up to 300 characters).</summary>
public sealed record ModerateReviewRequest(ReviewModeration? Action, string? Note);
