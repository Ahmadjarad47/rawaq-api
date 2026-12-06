namespace Rawaq.Application.Features.MasterData.SiteProjects.Common;

/// <summary>A public-site project for the admin (all of them, active or not).</summary>
public sealed record SiteProjectResponse(
    Guid Id,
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
    int Order,
    uint Version);
