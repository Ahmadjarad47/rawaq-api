using Mediator;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Features.MasterData.Public.Queries.GetPublicMasterData;

namespace Rawaq.Application.Features.MasterData.Public.Common;

/// <summary><see cref="IMasterDataReader"/> over the cached public bundle query (same cache entry, same tag).</summary>
internal sealed class MasterDataReader(ISender sender) : IMasterDataReader
{
    public async Task<MasterDataBundle> GetBundleAsync(CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPublicMasterDataQuery(), cancellationToken);
        return result.IsSuccess ? result.Value : throw new InvalidOperationException($"Master data is not available: {result.Error.Code}.");
    }

    public async Task<MasterDataSettings> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        (await GetBundleAsync(cancellationToken)).Settings;

    public async Task<IReadOnlyList<LookupEntry>> GetLookupsAsync(string kind, CancellationToken cancellationToken = default) =>
        (await GetBundleAsync(cancellationToken)).Lookups.GetValueOrDefault(kind) ?? [];
}
