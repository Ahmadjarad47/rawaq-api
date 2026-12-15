using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.IntegrationTests.Infrastructure;


/// <summary>Wraps the real stream publisher and can be told to fail, like Redis being down.</summary>
public sealed class SwitchableStreamPublisher(RedisStreamPublisher inner) : IStreamPublisher
{
    public bool Fail { get; set; }

    public Task PublishAsync(IReadOnlyList<OutboxRow> rows, CancellationToken cancellationToken) =>
        Fail ? throw new InvalidOperationException("Simulated Redis outage.") : inner.PublishAsync(rows, cancellationToken);
}

/// <summary>
/// Wraps a real file store; its deletes can be told to fail, like the store being down. <see cref="BeforeDelete"/> runs before each delete (so a test can look at the database at that moment).
/// </summary>
public sealed class SwitchableFileStore(IFileStore inner) : IFileStore
{
    public bool FailDeletes { get; set; }

    public Func<string, Task>? BeforeDelete { get; set; }

    public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken) =>
        inner.SaveAsync(key, content, contentType, cancellationToken);

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken) => inner.OpenReadAsync(key, cancellationToken);

    public Task<IReadOnlyList<StoredObject>> ListAsync(string prefix, CancellationToken cancellationToken) => inner.ListAsync(prefix, cancellationToken);

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        if (BeforeDelete is not null)
        {
            await BeforeDelete(key);
        }

        if (FailDeletes)
        {
            throw new IOException("Simulated store outage.");
        }

        await inner.DeleteAsync(key, cancellationToken);
    }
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
