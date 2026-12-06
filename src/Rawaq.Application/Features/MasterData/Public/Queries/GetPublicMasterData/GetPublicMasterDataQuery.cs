using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.MasterData.Public.Queries.GetPublicMasterData;

/// <summary>
/// The whole public bundle: lookups of the nine kinds, settings, active projects. Cached for an hour under <c>rawaq:v1:masterdata:bundle</c>
/// with the tag <c>master-data</c>, so a request with a matching <c>If-None-Match</c> never reaches the database.
/// </summary>
public sealed record GetPublicMasterDataQuery : ICachedQuery<MasterDataBundle>
{
    public string CacheKey => "masterdata:bundle";

    public IReadOnlyCollection<string> Tags => ["master-data"];

    public TimeSpan? Duration => TimeSpan.FromHours(1);
}
