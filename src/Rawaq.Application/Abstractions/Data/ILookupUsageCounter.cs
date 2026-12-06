using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Abstractions.Data;

/// <summary>
/// A usage counter over lookups. Besides one lookup it counts a whole kind in one <c>GROUP BY</c> (for the usage screen).
/// A counter answers 0 for kinds it does not use. Register with <see cref="Common.Usage.UsageRegistration.AddLookupUsageCounter{TCounter}"/>.
/// </summary>
public interface ILookupUsageCounter : IUsageCounter<LookupRef>
{
    /// <summary>Usage per code for one kind (codes with no usage are absent).</summary>
    Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken);
}
