using StackExchange.Redis;

namespace Rawaq.Infrastructure.Caching;

/// <summary>The Redis connection reserved for the broker's blocking <c>XREAD</c> loop (never used for anything else).</summary>
public sealed class EventStreamConnection(IConnectionMultiplexer multiplexer) : IDisposable
{
    public IConnectionMultiplexer Multiplexer { get; } = multiplexer;

    public void Dispose() => Multiplexer.Dispose();
}
