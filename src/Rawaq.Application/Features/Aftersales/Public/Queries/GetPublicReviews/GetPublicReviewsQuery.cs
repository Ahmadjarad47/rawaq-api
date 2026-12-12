using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Public.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Queries.GetPublicReviews;

/// <summary>R13 (spec 25): the approved reviews for the public site, newest first, <c>Limit</c> 1 to 24 (default 6), optionally from <c>MinRating</c> stars up. Cached 10 minutes under the tag <c>reviews-public</c>, which every review change drops.</summary>
public sealed record GetPublicReviewsQuery(int Limit, int? MinRating) : ICachedQuery<IReadOnlyList<PublicReviewItem>>
{
    public const int DefaultLimit = 6;
    public const int MaxLimit = 24;

    public string CacheKey => CacheKeys.For("reviews", "public", ("limit", Limit), ("min", MinRating));

    public IReadOnlyCollection<string> Tags => ["reviews-public"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
