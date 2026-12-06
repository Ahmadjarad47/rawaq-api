namespace Rawaq.Application.Abstractions.Caching;

/// <summary>What a cache factory produced and whether it may be stored (a failed query result must not be).</summary>
public readonly record struct CacheResult<T>(T Value, bool Store = true);
