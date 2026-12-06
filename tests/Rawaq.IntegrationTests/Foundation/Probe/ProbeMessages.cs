using FluentValidation;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.IntegrationTests.Foundation.Probe;

public sealed record ProbeItemDto(Guid Id, string Name, uint Version);

public sealed record ProbeList(List<ProbeItemDto> Items, int Total);

/// <summary>A cached query as a part would declare it; the pipeline behavior is run by hand in the probe endpoint.</summary>
public sealed record ProbeListQuery(string Bucket) : ICachedQuery<ProbeList>
{
    public string CacheKey => CacheKeys.For("probe", "list", ("bucket", Bucket));

    public IReadOnlyCollection<string> Tags => ["products"];

    public TimeSpan? Duration => null;
}

/// <summary>A command that saves and then fails: the transaction must roll everything back.</summary>
public sealed record ProbeFailCommand(string Name) : ICommand, ITransactionalCommand;

public sealed record ProbeValidateCommand(string Name) : ICommand;

internal sealed class ProbeValidateCommandValidator : AbstractValidator<ProbeValidateCommand>
{
    public ProbeValidateCommandValidator() => RuleFor(c => c.Name).NotEmpty();
}

public static class ProbeCounters
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Counts = new();

    public static int Runs(string bucket) => Counts.GetValueOrDefault(bucket);

    public static void Hit(string bucket) => Counts.AddOrUpdate(bucket, 1, (_, n) => n + 1);
}
