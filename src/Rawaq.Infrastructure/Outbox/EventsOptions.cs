namespace Rawaq.Infrastructure.Outbox;

/// <summary>Settings of the outbox, the Redis stream and the SSE broker (configuration section <c>Events</c>).</summary>
public sealed class EventsOptions
{
    public const string Section = "Events";

    /// <summary>False disables the outbox processor and cleanup job in this process (tests drive them by hand).</summary>
    public bool ProcessorEnabled { get; set; } = true;

    public string StreamKey { get; set; } = "rawaq:events";

    /// <summary>Approximate <c>MAXLEN</c> of the stream.</summary>
    public int StreamMaxLength { get; set; } = 20_000;

    public int BatchSize { get; set; } = 200;

    public int PingSeconds { get; set; } = 15;

    /// <summary>Bounded per-client buffer; the oldest event is dropped when a client does not read.</summary>
    public int ClientBuffer { get; set; } = 256;

    public int MaxConnectionsPerUser { get; set; } = 10;

    public int MaxConnectionsPerInstance { get; set; } = 2000;

    /// <summary>Retention of processed outbox rows.</summary>
    public int RetentionDays { get; set; } = 7;
}
