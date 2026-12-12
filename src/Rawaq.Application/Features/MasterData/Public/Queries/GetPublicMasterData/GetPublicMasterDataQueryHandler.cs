using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Public.Queries.GetPublicMasterData;

internal sealed class GetPublicMasterDataQueryHandler(IApplicationDbContext db) : IQueryHandler<GetPublicMasterDataQuery, MasterDataBundle>
{
    public async ValueTask<Result<MasterDataBundle>> Handle(GetPublicMasterDataQuery query, CancellationToken cancellationToken)
    {
        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var lookups = await db.Lookups.AsNoTracking().OrderBy(l => l.SortOrder).ThenBy(l => l.Code).ToListAsync(cancellationToken);
        var byKind = lookups.ToLookup(l => l.Kind);

        // Every kind is present, in the documented order, even when it has no entries.
        IReadOnlyDictionary<string, IReadOnlyList<LookupEntry>> grouped = LookupKinds.Public.ToDictionary(
            kind => kind,
            kind => (IReadOnlyList<LookupEntry>)[.. byKind[kind].Select(l => l.ToEntry())]);

        IReadOnlyList<ProjectEntry> projects = await db.SiteProjects.AsNoTracking()
            .Where(p => p.Active)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new ProjectEntry(p.Id, p.Sector, p.NameAr, p.NameEn, p.CityAr, p.CityEn, p.Doors, p.Year, p.Family, p.Color))
            .ToListAsync(cancellationToken);

        return new MasterDataBundle(
            grouped,
            new MasterDataSettings(settings.Sizes, settings.Presets, settings.Contact, settings.Production),
            projects);
    }
}
