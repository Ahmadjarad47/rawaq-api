using System.Threading.Channels;

namespace Rawaq.Infrastructure.Events;

/// <summary>
/// One connected SSE client: a bounded channel (<c>DropOldest</c>) so a client that does not read loses only its own oldest events
/// and never slows the broker or the other clients.
/// </summary>
public sealed class ClientSubscription : IDisposable
{
    private readonly Action<ClientSubscription> _onDispose;

    internal ClientSubscription(Guid userId, Guid? sessionId, int capacity, Action<ClientSubscription> onDispose)
    {
        UserId = userId;
        SessionId = sessionId;
        _onDispose = onDispose;
        Channel = System.Threading.Channels.Channel.CreateBounded<StreamEvent>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public Guid UserId { get; }

    public Guid? SessionId { get; }

    public Channel<StreamEvent> Channel { get; }

    public ChannelReader<StreamEvent> Reader => Channel.Reader;

    internal DateTimeOffset ConnectedAt { get; } = DateTimeOffset.UtcNow;

    public void Dispose()
    {
        Channel.Writer.TryComplete();
        _onDispose(this);
    }
}
