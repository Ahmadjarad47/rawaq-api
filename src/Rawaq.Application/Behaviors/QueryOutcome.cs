using Rawaq.Domain.Common;

namespace Rawaq.Application.Behaviors;

/// <summary>What the cache holds for a cached query: the value of a success, or the failure that is returned but never kept.</summary>
public sealed record QueryOutcome<TValue>(TValue? Value, Error? Error);
