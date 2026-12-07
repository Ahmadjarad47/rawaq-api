namespace Rawaq.Infrastructure.Analytics;

/// <summary>Settings of the live web analytics (configuration section <c>Analytics</c>).</summary>
public sealed class AnalyticsOptions
{
    public const string Section = "Analytics";

    /// <summary>Approximate <c>MAXLEN</c> of the Redis stream behind the feed, the live buckets and the hit broadcast (about 2.7 hits per second keep the full 6 minutes).</summary>
    public int StreamMaxLen { get; set; } = 1000;

    /// <summary>Capacity of the queue in front of the batch writer.</summary>
    public int ChannelCapacity { get; set; } = 10_000;

    /// <summary>The batch writer flushes at this many rows ...</summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>... or when the oldest queued row is this old.</summary>
    public int FlushMilliseconds { get; set; } = 1000;

    /// <summary>How long a snapshot is reused by new connections of one instance (0 disables the reuse).</summary>
    public int SnapshotCacheMilliseconds { get; set; } = 1000;

    /// <summary>Concurrent streams per user (the oldest is closed).</summary>
    public int MaxConnectionsPerUser { get; set; } = 3;

    public int MaxConnectionsPerInstance { get; set; } = 1000;

    /// <summary>Bounded buffer per stream client; the oldest frame is dropped when the client does not read.</summary>
    public int ClientBuffer { get; set; } = 256;

    /// <summary>Development only: a background generator posts simulated visits through the real ingestion path. Off in production.</summary>
    public bool DevTraffic { get; set; }

    /// <summary>False disables the partition and rollup jobs in this process (the partition job still runs once at start-up).</summary>
    public bool JobsEnabled { get; set; } = true;
}
