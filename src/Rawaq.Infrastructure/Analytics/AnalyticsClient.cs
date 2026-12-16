using System.Threading.Channels;
using Rawaq.Infrastructure.Events;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// One connected admin: a bounded buffer of frames (R13, the oldest is dropped when the client reads too slowly, so a slow client never holds up the others)
/// and the stream position its snapshot already covers.
/// </summary>
public sealed class AnalyticsClient : IDisposable
{
    private readonly Action<AnalyticsClient> _onDispose;

    public AnalyticsClient(Guid userId, Guid? sessionId, int buffer, Action<AnalyticsClient> onDispose)
    {
        UserId = userId;
        SessionId = sessionId;
        _onDispose = onDispose;
        Channel = System.Threading.Channels.Channel.CreateBounded<AnalyticsFrame>(new BoundedChannelOptions(buffer)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });
    }

    public Guid UserId { get; }

    /// <summary>The session the stream was opened under (a revoked session closes it).</summary>
    public Guid? SessionId { get; }

    public DateTimeOffset ConnectedAt { get; } = DateTimeOffset.UtcNow;

    public Channel<AnalyticsFrame> Channel { get; }

    /// <summary>The hits up to this position are in the snapshot already.</summary>
    public StreamId? SnapshotCovers { get; set; }

    /// <summary>Frames waiting for this client (for tests of the slow-client rule).</summary>
    public int Pending => Channel.Reader.Count;

    public void Dispose()
    {
        Channel.Writer.TryComplete();
        _onDispose(this);
    }
}
