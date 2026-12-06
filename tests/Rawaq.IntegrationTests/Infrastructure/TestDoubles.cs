using System.Collections.Concurrent;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>Test double for the permission resolver part 01 will supply: grants are set per user in the test.</summary>
public sealed class FakePermissionResolver : IPermissionResolver
{
    private readonly ConcurrentDictionary<(Guid, string), bool> _grants = new();

    public void Grant(Guid userId, string permission) => _grants[(userId, permission)] = true;

    public ValueTask<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        ValueTask.FromResult(_grants.ContainsKey((userId, permission)));
}

/// <summary>Wraps the real stream publisher and can be told to fail, like Redis being down.</summary>
public sealed class SwitchableStreamPublisher(RedisStreamPublisher inner) : IStreamPublisher
{
    public bool Fail { get; set; }

    public Task PublishAsync(IReadOnlyList<OutboxRow> rows, CancellationToken cancellationToken) =>
        Fail ? throw new InvalidOperationException("Simulated Redis outage.") : inner.PublishAsync(rows, cancellationToken);
}
