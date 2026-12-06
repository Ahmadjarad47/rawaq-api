namespace Rawaq.Application.Abstractions.Caching;

/// <summary>
/// Two-level cache (memory + Redis, synchronised across instances by a backplane). Never the source of truth.
/// Entries carry tags; a write invalidates by tag after its commit (see <see cref="IAfterCommit"/>).
/// </summary>
public interface ICacheService
{
    /// <summary>Returns the cached value or runs <paramref name="factory"/> once (single flight per key) and stores its value.</summary>
    Task<T> GetOrSetAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        IReadOnlyCollection<string> tags,
        TimeSpan? duration = null,
        CancellationToken cancellationToken = default);

    /// <summary>Like <c>GetOrSetAsync</c> but the factory decides per result whether it is stored.</summary>
    Task<T> GetOrSetConditionalAsync<T>(
        string key,
        Func<CancellationToken, Task<CacheResult<T>>> factory,
        IReadOnlyCollection<string> tags,
        TimeSpan? duration = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// For security decisions (permissions, sessions): like <c>GetOrSetConditionalAsync</c>, but an evicted entry is never answered
    /// with its old value, not even when the factory is slow or fails, and there is no background refresh. Revoking access applies at once.
    /// </summary>
    Task<T> GetOrSetStrictAsync<T>(
        string key,
        Func<CancellationToken, Task<CacheResult<T>>> factory,
        IReadOnlyCollection<string> tags,
        TimeSpan duration,
        CancellationToken cancellationToken = default);

    Task RemoveByTagAsync(string tag, CancellationToken cancellationToken = default);

    Task RemoveByTagAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}
