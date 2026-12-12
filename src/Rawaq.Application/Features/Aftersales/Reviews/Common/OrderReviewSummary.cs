using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>The review line of the order page (spec 25 section 5): its status and the stars once rated.</summary>
public sealed record OrderReviewSummary(ReviewStatus Status, int? Rating);
