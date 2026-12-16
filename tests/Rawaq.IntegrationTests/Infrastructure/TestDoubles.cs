using Microsoft.AspNetCore.Builder;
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

/// <summary>
/// An S3 client (<see cref="Amazon.S3.IAmazonS3"/>) whose every listing page says it is truncated but carries no continuation token, as a broken S3-compatible service could answer.
/// It counts the listing calls; any other call throws. Made with <c>DispatchProxy.Create&lt;IAmazonS3, TruncatedListingS3&gt;()</c>, so it cannot be sealed.
/// </summary>
public class TruncatedListingS3 : System.Reflection.DispatchProxy
{
    public int ListCalls { get; private set; }

    protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod?.Name)
        {
            case nameof(Amazon.S3.IAmazonS3.ListObjectsV2Async):
                // A test that loops forever would hang the run: give up after a few pages.
                if (++ListCalls > 5)
                {
                    throw new InvalidOperationException("The store asked for the same listing again and again.");
                }

                return Task.FromResult(new Amazon.S3.Model.ListObjectsV2Response
                {
                    IsTruncated = true,
                    NextContinuationToken = null,
                    S3Objects = [new Amazon.S3.Model.S3Object { Key = "t/a.bin", Size = 1, LastModified = DateTime.UtcNow }],
                });
            case nameof(IDisposable.Dispose):
                return null;
            default:
                throw new NotSupportedException(targetMethod?.Name);
        }
    }
}

/// <summary>
/// Wraps a real file store and holds every write whose key <paramref name="gated"/> picks until <paramref name="parties"/> such writes are waiting (or ten seconds passed), then lets
/// them all go: requests that write those files are past their reads together, so their saves race for real.
/// </summary>
public sealed class BarrierFileStore(IFileStore inner, int parties, Func<string, bool> gated) : IFileStore
{
    private readonly TaskCompletionSource _all = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _waiting;

    public async Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        if (gated(key))
        {
            if (Interlocked.Increment(ref _waiting) >= parties)
            {
                _all.TrySetResult();
            }

            await Task.WhenAny(_all.Task, Task.Delay(TimeSpan.FromSeconds(10), cancellationToken));
        }

        await inner.SaveAsync(key, content, contentType, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken) => inner.OpenReadAsync(key, cancellationToken);

    public Task<IReadOnlyList<StoredObject>> ListAsync(string prefix, CancellationToken cancellationToken) => inner.ListAsync(prefix, cancellationToken);

    public Task DeleteAsync(string key, CancellationToken cancellationToken) => inner.DeleteAsync(key, cancellationToken);
}

/// <summary>
/// The test server has no client address: this sets it from the <c>X-Test-Client-Ip</c> header, so a test can play two different
/// clients (for example the per-client sign-in lock).
/// </summary>
public sealed class TestClientIpStartupFilter : Microsoft.AspNetCore.Hosting.IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(Header, out var value) && System.Net.IPAddress.TryParse(value.ToString(), out var ip))
            {
                context.Connection.RemoteIpAddress = ip;
            }

            await nextMiddleware(context);
        });
        next(app);
    };
}

/// <summary>
/// A Redis connection (<see cref="StackExchange.Redis.IConnectionMultiplexer"/>) that forwards everything to the real one except <c>INCR</c>, which fails as if Redis were
/// down at that moment. Made with <see cref="Wrap"/>, so it cannot be sealed.
/// </summary>
public class FailingIncrementRedis : System.Reflection.DispatchProxy
{
    private object _inner = null!;

    public static StackExchange.Redis.IConnectionMultiplexer Wrap(StackExchange.Redis.IConnectionMultiplexer inner)
    {
        var proxy = Create<StackExchange.Redis.IConnectionMultiplexer, FailingIncrementRedis>();
        ((FailingIncrementRedis)(object)proxy)._inner = inner;
        return proxy;
    }

    protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod!.Name == nameof(StackExchange.Redis.IDatabase.StringIncrementAsync))
        {
            throw new StackExchange.Redis.RedisException("INCR failed (test).");
        }

        var result = targetMethod.Invoke(_inner, args);
        if (result is StackExchange.Redis.IDatabase database && targetMethod.Name == nameof(StackExchange.Redis.IConnectionMultiplexer.GetDatabase))
        {
            var proxy = Create<StackExchange.Redis.IDatabase, FailingIncrementRedis>();
            ((FailingIncrementRedis)(object)proxy)._inner = database;
            return proxy;
        }

        return result;
    }
}
