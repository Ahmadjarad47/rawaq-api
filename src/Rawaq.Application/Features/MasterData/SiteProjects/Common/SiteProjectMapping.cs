using System.Linq.Expressions;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Common;

internal static class SiteProjectMapping
{
    public static readonly Expression<Func<SiteProject, SiteProjectResponse>> Projection = p => new SiteProjectResponse(
        p.Id, p.Sector, p.NameAr, p.NameEn, p.CityAr, p.CityEn, p.Doors, p.Year, p.Family, p.Color, p.Active, p.SortOrder, p.Version);

    private static readonly Func<SiteProject, SiteProjectResponse> Compiled = Projection.Compile();

    public static SiteProjectResponse ToResponse(this SiteProject project) => Compiled(project);
}
