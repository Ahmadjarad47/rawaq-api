using Microsoft.EntityFrameworkCore;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.IntegrationTests.Infrastructure;


/// <summary>Wraps the real stream publisher and can be told to fail, like Redis being down.</summary>
public sealed class SwitchableStreamPublisher(RedisStreamPublisher inner) : IStreamPublisher
{
    public bool Fail { get; set; }

    public Task PublishAsync(IReadOnlyList<OutboxRow> rows, CancellationToken cancellationToken) =>
        Fail ? throw new InvalidOperationException("Simulated Redis outage.") : inner.PublishAsync(rows, cancellationToken);
}

/// <summary>Counts the SQL commands the API sends to PostgreSQL (to prove a request was answered without touching the database).</summary>
public sealed class SqlCounter : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
{
    /// <summary>When true, every reader command is kept in <see cref="Captured"/> (text and parameters) so a test can replay it with EXPLAIN.</summary>
    public bool Capture { get; set; }

    public System.Collections.Concurrent.ConcurrentQueue<(string Text, (string Name, object? Value)[] Parameters)> Captured { get; } = new();

    private long _count;

    public long Count => Interlocked.Read(ref _count);

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
        System.Data.Common.DbCommand command,
        Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
        Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        if (Capture)
        {
            Captured.Enqueue((command.CommandText, [.. command.Parameters.Cast<System.Data.Common.DbParameter>().Select(p => (p.ParameterName, p.Value))]));
        }

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> NonQueryExecutingAsync(
        System.Data.Common.DbCommand command,
        Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
        Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<object>> ScalarExecutingAsync(
        System.Data.Common.DbCommand command,
        Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
        Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }
}

/// <summary>
/// A stand-in for the inventory part (07): switch <see cref="Available"/> on and put stock items in <see cref="Items"/> to test the BOM checks and costs;
/// switched off it behaves like the default <c>UnavailableStockItemReader</c>.
/// </summary>
public sealed class FakeStockItemReader : Rawaq.Application.Abstractions.Inventory.IStockItemReader
{
    public bool Available { get; set; }

    public Dictionary<Guid, Rawaq.Application.Abstractions.Inventory.StockItemInfo> Items { get; } = [];

    public bool IsAvailable => Available;

    public Task<IReadOnlyList<Rawaq.Application.Abstractions.Inventory.StockItemInfo>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Rawaq.Application.Abstractions.Inventory.StockItemInfo>>([.. ids.Where(Items.ContainsKey).Select(id => Items[id])]);

    public Guid Add(string name, decimal cost, string unit = "متر")
    {
        var id = Guid.CreateVersion7();
        Items[id] = new(id, name, unit, cost, true);
        return id;
    }

    public void Reset()
    {
        Available = false;
        Items.Clear();
    }
}
