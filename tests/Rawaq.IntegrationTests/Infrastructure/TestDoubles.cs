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

/// <summary>A stand-in for the orders part (06): a product usage counter that answers <see cref="Count"/> (source <c>orders</c>).</summary>
public sealed class FakeProductUsage : Rawaq.Application.Abstractions.Data.IUsageCounter<Rawaq.Domain.Catalog.Product>
{
    public int Count { get; set; }

    public string Source => "orders";

    public Task<int> CountAsync(Rawaq.Domain.Catalog.Product target, CancellationToken cancellationToken) => Task.FromResult(Count);
}

/// <summary>A stand-in for the orders part (06): a customer usage counter that answers <see cref="Count"/> (source <c>orders</c>).</summary>
public sealed class FakeCustomerUsage : Rawaq.Application.Abstractions.Data.IUsageCounter<Rawaq.Domain.Crm.Customer>
{
    public int Count { get; set; }

    public string Source => "orders";

    public Task<int> CountAsync(Rawaq.Domain.Crm.Customer target, CancellationToken cancellationToken) => Task.FromResult(Count);
}

/// <summary>One row of the test table <c>test.probe_customer_stats</c> (what the orders part will compute from sales.orders).</summary>
public sealed class ProbeStatRow
{
    public Guid CustomerId { get; set; }

    public int Orders { get; set; }

    public decimal Total { get; set; }

    public decimal Paid { get; set; }
}

/// <summary>
/// A stand-in for the orders part (06): the customer statistics come from the test table <c>test.probe_customer_stats</c>, composed into the
/// same SQL as the customer list, so sorting by the totals is proven to happen in the database.
/// </summary>
public sealed class FakeCustomerOrderStats(Rawaq.Infrastructure.Persistence.ApplicationDbContext db) : Rawaq.Application.Abstractions.Crm.ICustomerOrderStats
{
    public IQueryable<Rawaq.Application.Abstractions.Crm.CustomerOrderTotals> Totals() =>
        db.Database.SqlQuery<ProbeStatRow>($"SELECT customer_id, orders, total, paid FROM test.probe_customer_stats")
            .Select(r => new Rawaq.Application.Abstractions.Crm.CustomerOrderTotals { CustomerId = r.CustomerId, Orders = r.Orders, Total = r.Total, Paid = r.Paid });
}
