using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Aftersales.Reviews.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviews;

/// <summary>A page of reviews (spec 25 section 5): by status, stars, team, submission day and a free text; the newest submission first, then the newest prepared.</summary>
public sealed record GetReviewsQuery(ReviewFilter Filter, int Page, int PageSize) : IQuery<PagedList<ReviewListItem>>;
