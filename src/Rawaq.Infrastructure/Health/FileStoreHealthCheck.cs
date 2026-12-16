using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rawaq.Infrastructure.Files;

namespace Rawaq.Infrastructure.Health;

/// <summary>
/// Spec 28: the file store is a hard dependency (attachments, product photos and models), so it is on the readiness check. One probe of the configured store: a one-key listing of the
/// bucket on S3, a write and its removal in the folder on the local store. Unhealthy when it fails or takes more than three seconds.
/// </summary>
public sealed class FileStoreHealthCheck(IFileStoreProbe store) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await store.ProbeAsync(timeout.Token);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("The file store did not answer.", ex);
        }
    }
}
