namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>What a technician write answers: the record after it, and whether this was a replay of a key already used (spec 17 R6; the API adds <c>Idempotent-Replay: true</c>).</summary>
public sealed record TechWrite<T>(T Value, bool Replayed);
