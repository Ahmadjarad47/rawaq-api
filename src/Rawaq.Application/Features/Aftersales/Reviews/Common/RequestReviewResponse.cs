using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>The answer of a manual review request: the review, its status, how many requests were sent and the private link (for the office to copy).</summary>
public sealed record RequestReviewResponse(Guid ReviewId, ReviewStatus Status, int RequestCount, string PublicUrl);
