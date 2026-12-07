namespace Rawaq.Application.Abstractions.Activity;

/// <summary>What an activity line is about: the SSE and cache topic, the record id and its human number (<c>ORD-2026-00028</c>).</summary>
public sealed record ActivitySubject(string Topic, Guid EntityId, string? Ref = null);
