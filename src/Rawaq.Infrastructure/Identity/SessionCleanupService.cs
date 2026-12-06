using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.Infrastructure.Identity;

/// <summary>
/// Nightly at 03:00 Kuwait (00:00 UTC): deletes expired refresh tokens and sessions that ended (revoked or expired) more than
/// 30 days ago. A session advisory lock makes it run on one instance only.
/// </summary>
public sealed partial class SessionCleanupService(
    NpgsqlDataSource dataSource,
    IClock clock,
    IOptions<EventsOptions> options,
    ILogger<SessionCleanupService> logger) : BackgroundService
{
    private const long LockKey = 7_301_002;

    /// <summary>How long an ended session stays visible before it is deleted.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessorEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = clock.UtcNow;
                var next = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(1);
                await Task.Delay(next - now, stoppingToken);
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }

    /// <summary>Returns the number of refresh tokens and sessions deleted ((0, 0) when another instance holds the lock).</summary>
    public async Task<(int Tokens, int Sessions)> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var tryLock = new NpgsqlCommand("SELECT pg_try_advisory_lock($1)", connection))
        {
            tryLock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            if (!(bool)(await tryLock.ExecuteScalarAsync(cancellationToken))!)
            {
                return (0, 0);
            }
        }

        try
        {
            var now = clock.UtcNow;
            var cutoff = now - Retention;
            var tokens = await DeleteAsync(connection, "DELETE FROM identity.refresh_tokens WHERE expires_at < $1", now, cancellationToken);
            var sessions = await DeleteAsync(
                connection,
                "DELETE FROM identity.sessions WHERE (revoked_at IS NOT NULL AND revoked_at < $1) OR expires_at < $1",
                cutoff,
                cancellationToken);
            return (tokens, sessions);
        }
        finally
        {
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
            unlock.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = LockKey });
            await unlock.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    private static async Task<int> DeleteAsync(NpgsqlConnection connection, string sql, DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = cutoff });
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session cleanup failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
