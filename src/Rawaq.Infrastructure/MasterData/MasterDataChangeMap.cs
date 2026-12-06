using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.MasterData;

/// <summary>
/// Part 02 topics and tags (spec 02 section 6). Lookups and projects also drop the derived tag <c>master-data</c> (the public bundle and the
/// reader); the settings document drops <c>master-data</c> and <c>eta</c> (the production calendar changes delivery dates).
/// </summary>
public sealed class MasterDataChangeMap : ChangeMap
{
    public MasterDataChangeMap()
    {
        Map<Lookup>("lookups", e => e.Id, _ => ["master-data"]);
        Map<AppSettings>("settings", e => e.Id, _ => ["master-data", "eta"]);
        Map<SiteProject>("site-projects", e => e.Id, _ => ["master-data"]);
    }
}
