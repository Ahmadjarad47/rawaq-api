using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Analytics.Hits.Common;

namespace Rawaq.Application.Features.Analytics.Hits.Queries.GetHits;

/// <summary>The stored hits of one Kuwait <c>Day</c>, newest first, by keyset (<c>after</c> is the cursor of the previous page; <c>limit</c> up to 200). Not cached: it is the raw log.</summary>
public sealed record GetHitsQuery(DateOnly Day, string? After, int? Limit) : IQuery<CursorPage<HitResponse>>;
