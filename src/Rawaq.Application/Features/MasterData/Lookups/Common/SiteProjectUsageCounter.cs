using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Common;

/// <summary>Source <c>site-projects</c>: the public-site projects that use a sector, a door family or a door colour.</summary>
internal sealed class SiteProjectUsageCounter(IApplicationDbContext db) : ILookupUsageCounter
{
    public string Source => "site-projects";

    public Task<int> CountAsync(LookupRef target, CancellationToken cancellationToken)
    {
        var code = target.Code;
        return target.Kind switch
        {
            LookupKinds.Sector => db.SiteProjects.CountAsync(
                p => EF.Property<string>(p, "SectorKind") == LookupKinds.Sector && p.Sector == code, cancellationToken),
            LookupKinds.DoorFamily => db.SiteProjects.CountAsync(
                p => EF.Property<string>(p, "FamilyKind") == LookupKinds.DoorFamily && p.Family == code, cancellationToken),
            LookupKinds.DoorColor => db.SiteProjects.CountAsync(
                p => EF.Property<string>(p, "ColorKind") == LookupKinds.DoorColor && p.Color == code, cancellationToken),
            _ => Task.FromResult(0),
        };
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByCodeAsync(string kind, CancellationToken cancellationToken)
    {
        var projects = db.SiteProjects.AsNoTracking();
        return kind switch
        {
            LookupKinds.Sector => await projects.GroupBy(p => p.Sector).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken),
            LookupKinds.DoorFamily => await projects.GroupBy(p => p.Family).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken),
            LookupKinds.DoorColor => await projects.GroupBy(p => p.Color).Select(g => new { Code = g.Key, N = g.Count() })
                .ToDictionaryAsync(g => g.Code, g => g.N, cancellationToken),
            _ => new Dictionary<string, int>(),
        };
    }
}
