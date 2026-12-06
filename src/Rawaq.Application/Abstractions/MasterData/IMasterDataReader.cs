namespace Rawaq.Application.Abstractions.MasterData;

/// <summary>
/// Cached read of the master data for the parts that price, plan and report (05, 08, 09). It is the same cached bundle the public endpoint
/// serves (tag <c>master-data</c>), so a lookup or settings change is visible at once and no table is read directly.
/// </summary>
public interface IMasterDataReader
{
    Task<MasterDataBundle> GetBundleAsync(CancellationToken cancellationToken = default);

    Task<MasterDataSettings> GetSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>The lookups of one kind in display order (active and inactive).</summary>
    Task<IReadOnlyList<LookupEntry>> GetLookupsAsync(string kind, CancellationToken cancellationToken = default);
}
