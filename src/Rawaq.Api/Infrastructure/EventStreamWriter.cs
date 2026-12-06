using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Rawaq.Infrastructure.Events;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// The body of <c>GET /events/stream</c>. Order: the client is already registered (live events are buffered), then the missed
/// events are replayed from the stream, then the buffer is drained skipping what the replay covered. The first message carries
/// <c>retry: 3000</c>; a <c>ping</c> is sent whenever 15 seconds pass without an event; <c>reset</c> tells the client to refetch.
/// </summary>
public static class EventStreamWriter
{
    private static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(3000);

    public static async IAsyncEnumerable<SseItem<string>> WriteAsync(
        EventStreamBroker broker,
        ClientSubscription client,
        string? lastEventId,
        TimeSpan pingEvery,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        try
        {
            yield return new SseItem<string>(SseMessages.Empty, "ping") { ReconnectionInterval = Retry };

            StreamId? replayedUpTo = null;
            if (!string.IsNullOrEmpty(lastEventId))
            {
                var replay = await broker.ReplayAsync(lastEventId, cancellationToken);
                if (replay.Reset)
                {
                    yield return new SseItem<string>(SseMessages.Empty, "reset");
                }
                else
                {
                    replayedUpTo = replay.After;
                    foreach (var streamEvent in replay.Events)
                    {
                        replayedUpTo = StreamId.TryParse(streamEvent.Id, out var id) ? id : replayedUpTo;
                        if (await broker.IsVisibleAsync(streamEvent, client, cancellationToken))
                        {
                            yield return ToItem(streamEvent);
                        }
                    }
                }
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                var state = await WaitAsync(client, pingEvery, cancellationToken);
                if (state == WaitState.Closed)
                {
                    yield break;
                }

                if (state == WaitState.Idle)
                {
                    yield return new SseItem<string>(SseMessages.Empty, "ping");
                    continue;
                }

                while (client.Reader.TryRead(out var streamEvent))
                {
                    if (replayedUpTo is { } covered && StreamId.TryParse(streamEvent.Id, out var id) && id <= covered)
                    {
                        continue;
                    }

                    yield return ToItem(streamEvent);
                }
            }
        }
        finally
        {
            client.Dispose();
        }
    }

    private static SseItem<string> ToItem(StreamEvent streamEvent)
    {
        var (type, data) = SseMessages.From(streamEvent);
        return new SseItem<string>(data, type) { EventId = streamEvent.Id };
    }

    private static async Task<WaitState> WaitAsync(ClientSubscription client, TimeSpan pingEvery, CancellationToken cancellationToken)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        idle.CancelAfter(pingEvery);
        try
        {
            return await client.Reader.WaitToReadAsync(idle.Token) ? WaitState.Ready : WaitState.Closed;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return WaitState.Idle;
        }
        catch (OperationCanceledException)
        {
            return WaitState.Closed;
        }
    }

    private enum WaitState
    {
        Ready,
        Idle,
        Closed,
    }
}
