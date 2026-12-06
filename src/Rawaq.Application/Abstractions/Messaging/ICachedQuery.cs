namespace Rawaq.Application.Abstractions.Messaging;

/// <summary>
/// A query whose successful result is cached by <c>QueryCachingBehavior</c>. Build the key with <see cref="Caching.CacheKeys"/>;
/// queries with free-text search must not be cached.
/// </summary>
public interface ICachedQuery
{
    string CacheKey { get; }

    /// <summary>Invalidation tags (see the ChangeMap); a write to any of them evicts the entry.</summary>
    IReadOnlyCollection<string> Tags { get; }

    /// <summary>Null uses the cache default (5 minutes).</summary>
    TimeSpan? Duration { get; }
}

public interface ICachedQuery<TResponse> : IQuery<TResponse>, ICachedQuery;
