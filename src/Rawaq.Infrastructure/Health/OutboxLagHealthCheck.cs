using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Infrastructure.Health;

/// <summary>Degraded when the oldest unprocessed outbox row is older than 60 seconds (the publisher is stuck or Redis is down).</summary>
public sealed class OutboxLagHealthCheck(NpgsqlDataSource dataSource, IClock clock) : IHealthCheck
{
    private static readonly TimeSpan MaxLag = TimeSpan.FromSeconds(60);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT min(occurred_at) FROM outbox.messages WHERE processed_at IS NULL");
            var oldest = await command.ExecuteScalarAsync(cancellationToken);
            if (oldest is DateTime or DateTimeOffset)
            {
                var at = oldest is DateTimeOffset o ? o : new DateTimeOffset(DateTime.SpecifyKind((DateTime)oldest, DateTimeKind.Utc));
                var lag = clock.UtcNow - at;
                if (lag > MaxLag)
                {
                    return HealthCheckResult.Degraded($"The oldest unpublished outbox row is {lag.TotalSeconds:0} seconds old.");
                }
            }

            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Degraded("The outbox lag could not be read.", ex);
        }
    }
}
