using System.Threading.Channels;

namespace Rawaq.Infrastructure.Persistence.Outbox;

/// <summary>
/// The in-process wake-up of this instance's outbox processor, raised after a transaction that wrote outbox rows commits.
/// It replaces <c>pg_notify</c>: a NOTIFY makes every notifying commit take one database-wide lock and hold it through its WAL
/// flush, so concurrent writes commit one fsync at a time and a slow flush stalls them all. Other instances pick the rows up on
/// their one-second poll. Signals coalesce (one pending wake-up at most), so a burst of commits costs one batch run.
/// </summary>
public sealed class OutboxSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    /// <summary>Wakes the processor (never blocks; a wake-up already pending absorbs this one).</summary>
    public void Notify() => _channel.Writer.TryWrite(true);

    /// <summary>Waits until <see cref="Notify"/> is called or <paramref name="timeout"/> passes, then clears the pending wake-up.</summary>
    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timer.CancelAfter(timeout);
        try
        {
            await _channel.Reader.WaitToReadAsync(timer.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // the poll interval passed without a signal
        }

        _channel.Reader.TryRead(out _);
    }
}
