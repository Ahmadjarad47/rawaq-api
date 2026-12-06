using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.SiteProjects.Common;

/// <summary>The body of create and update. <c>sector</c>, <c>family</c> and <c>color</c> are lookup codes.</summary>
public sealed record SiteProjectRequest(
    string Sector,
    string NameAr,
    string NameEn,
    string CityAr,
    string CityEn,
    int Doors,
    int Year,
    string Family,
    string Color,
    bool Active,
    int Order)
{
    public SiteProjectDraft ToDraft() => new(
        Sector ?? string.Empty, NameAr ?? string.Empty, NameEn ?? string.Empty, CityAr ?? string.Empty, CityEn ?? string.Empty,
        Doors, Year, Family ?? string.Empty, Color ?? string.Empty, Active, Order);
}
