namespace Rawaq.Application.Common;

/// <summary>The outcome of an upsert: the saved value and whether it was created (HTTP 201) or replaced (200).</summary>
public sealed record Upserted<T>(T Value, bool Created);
