using Microsoft.Extensions.Hosting;

namespace Rawaq.Infrastructure.Persistence;

/// <summary>Builds the merged ChangeMap at startup so a mapping error (duplicate entity, unknown topic) stops the host immediately.</summary>
public sealed class ChangeMapValidator(ChangeMapRegistry registry) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => registry.Count >= 0 ? Task.CompletedTask : Task.FromCanceled(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
