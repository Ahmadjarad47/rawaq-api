using Rawaq.Infrastructure.Events;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>One piece of the SSE body, already formatted. <c>StreamId</c> is set for a <c>hit</c> frame (the position in the Redis stream, to skip what a snapshot already holds).</summary>
public readonly record struct AnalyticsFrame(string Text, StreamId? StreamId);
