using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Analytics;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>A hit waiting for the database and whether it started a session.</summary>
public readonly record struct QueuedHit(HitRecord Hit, bool NewSession);

/// <summary>
/// R6: the bounded queue (10,000 by default) between the request and the batch writer. A full queue refuses the hit at once (it is counted and logged by the caller)
/// instead of making the request wait.
/// </summary>
public sealed class PageHitChannel(IOptions<AnalyticsOptions> options) : IPageHitSink
{
    private long _dropped;

    public Channel<QueuedHit> Channel { get; } = System.Threading.Channels.Channel.CreateBounded<QueuedHit>(new BoundedChannelOptions(Math.Max(1, options.Value.ChannelCapacity))
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
    });

    public long Dropped => Interlocked.Read(ref _dropped);

    public bool TryWrite(HitRecord hit, bool newSession)
    {
        if (Channel.Writer.TryWrite(new QueuedHit(hit, newSession)))
        {
            return true;
        }

        Interlocked.Increment(ref _dropped);
        return false;
    }
}
