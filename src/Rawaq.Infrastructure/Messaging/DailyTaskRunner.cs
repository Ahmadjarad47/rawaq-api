using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Outbox;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Messaging;

/// <summary>
/// The one place where daily tasks run (spec 18 R15 to R17). Every 5 minutes, when the Kuwait hour has reached <c>daily_tasks_hour</c>, each registered <see cref="IDailyTask"/> claims today with
/// <c>INSERT ... ON CONFLICT DO NOTHING</c> on <c>(task_code, day)</c>: the instance whose insert wins runs it, so a task runs once a day however many instances race. A task runs in its own scope and
/// transaction; a failure is recorded and retried after 30 minutes, up to 3 attempts a day. A server that was down at the hour runs the tasks as soon as it is up, the same day (R16).
/// </summary>
public sealed partial class DailyTaskRunner(
    IServiceScopeFactory scopes, NpgsqlDataSource dataSource, IClock clock, IOptions<EventsOptions> events, ILogger<DailyTaskRunner> logger) : BackgroundService, IDailyTaskRunner
{
    private static readonly TimeSpan Kuwait = TimeSpan.FromHours(3);
    private static readonly TimeSpan StaleRunning = TimeSpan.FromHours(1);

    public IReadOnlyList<IDailyTask> Tasks
    {
        get
        {
            // The tasks are scoped services; only their code and name are used after the scope ends.
            using var scope = scopes.CreateScope();
            return [.. scope.ServiceProvider.GetServices<IDailyTask>()];
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!events.Value.ProcessorEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogTickFailed(logger, ex);
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }

    /// <summary>One check: runs every task that is due (not started today, or failed and ready to retry). Returns how many ran.</summary>
    public async Task<int> TickAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = clock.Today;
        var hour = await ReadHourAsync(cancellationToken);
        if ((now.UtcDateTime + Kuwait).Hour < hour)
        {
            return 0;
        }

        var ran = 0;
        foreach (var code in Tasks.Select(t => t.Code))
        {
            if (await ClaimAsync(code, today, now, cancellationToken))
            {
                await ExecuteTaskAsync(code, today, cancellationToken);
                ran++;
            }
        }

        return ran;
    }

    public async Task<Result<DailyTaskRunResult>> RunNowAsync(string code, CancellationToken cancellationToken)
    {
        if (Tasks.All(t => t.Code != code))
        {
            return DailyTaskErrors.NotFound;
        }

        var now = clock.UtcNow;
        var today = clock.Today;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var upsert = new NpgsqlCommand(
            """
            INSERT INTO messaging.daily_job_runs (task_code, day, status, attempt, started_at) VALUES ($1, $2, 'running', 1, $3)
            ON CONFLICT (task_code, day) DO UPDATE SET status = 'running', attempt = daily_job_runs.attempt + 1, started_at = $3, finished_at = NULL, summary = NULL, error = NULL
            WHERE daily_job_runs.status <> 'running' OR daily_job_runs.started_at < $4
            """,
            connection);
        upsert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = code });
        upsert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = today });
        upsert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now });
        upsert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now - StaleRunning });
        if (await upsert.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return DailyTaskErrors.Running;
        }

        return await ExecuteTaskAsync(code, today, cancellationToken);
    }

    private async Task<DailyTaskRunResult> ExecuteTaskAsync(string code, DateOnly day, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var task = scope.ServiceProvider.GetServices<IDailyTask>().First(t => t.Code == code);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        try
        {
            var summary = string.Empty;
            await db.InTransactionAsync(async token =>
            {
                summary = (await task.RunAsync(day, token)).Summary;
                await db.SaveChangesAsync(token);
                return Result.Success();
            }, cancellationToken);
            await FinishAsync(code, day, DailyJobRun.Done, summary, null);
            return new DailyTaskRunResult(DailyJobRun.Done, summary);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogTaskFailed(logger, ex, code);
            var error = ex.Message.Length <= 500 ? ex.Message : ex.Message[..499] + "…";
            await FinishAsync(code, day, DailyJobRun.Failed, null, error);
            return new DailyTaskRunResult(DailyJobRun.Failed, error);
        }
    }

    private async Task<int> ReadHourAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("SELECT daily_tasks_hour FROM masterdata.settings LIMIT 1");
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken) ?? 7, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>R15: wins the day for a task (first insert), or takes a failed run whose 30 minutes are over (or a run that stopped long ago) for its next attempt.</summary>
    private async Task<bool> ClaimAsync(string code, DateOnly day, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var insert = new NpgsqlCommand(
            "INSERT INTO messaging.daily_job_runs (task_code, day, status, attempt, started_at) VALUES ($1, $2, 'running', 1, $3) ON CONFLICT (task_code, day) DO NOTHING", connection))
        {
            insert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = code });
            insert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = day });
            insert.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now });
            if (await insert.ExecuteNonQueryAsync(cancellationToken) == 1)
            {
                return true;
            }
        }

        await using var retry = new NpgsqlCommand(
            """
            UPDATE messaging.daily_job_runs SET status = 'running', attempt = attempt + 1, started_at = $3, finished_at = NULL, error = NULL
            WHERE task_code = $1 AND day = $2 AND attempt < $4
              AND ((status = 'failed' AND finished_at <= $5) OR (status = 'running' AND started_at < $6))
            """,
            connection);
        retry.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = code });
        retry.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = day });
        retry.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now });
        retry.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Smallint, Value = (short)DailyJobRun.MaxAttempts });
        retry.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now - DailyJobRun.RetryAfter });
        retry.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = now - StaleRunning });
        return await retry.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    private async Task FinishAsync(string code, DateOnly day, string status, string? summary, string? error)
    {
        await using var command = dataSource.CreateCommand(
            "UPDATE messaging.daily_job_runs SET status = $3, finished_at = $4, summary = $5, error = $6 WHERE task_code = $1 AND day = $2");
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = code });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Date, Value = day });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = status });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = clock.UtcNow });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)summary ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)error ?? DBNull.Value });
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Daily task check failed")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Daily task {Code} failed")]
    private static partial void LogTaskFailed(ILogger logger, Exception exception, string code);
}
