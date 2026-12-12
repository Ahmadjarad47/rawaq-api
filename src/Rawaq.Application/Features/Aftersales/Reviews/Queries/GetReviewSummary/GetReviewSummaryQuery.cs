using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Reviews.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewSummary;

/// <summary>The count, average, star distribution, response rate and per-team numbers of the reviews of a period (the Kuwait days <c>From</c> to <c>To</c>, both optional). Staff only (R14).</summary>
public sealed record GetReviewSummaryQuery(DateOnly? From, DateOnly? To) : IQuery<ReviewSummaryResponse>;
