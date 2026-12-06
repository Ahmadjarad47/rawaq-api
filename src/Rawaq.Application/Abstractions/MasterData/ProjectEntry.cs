namespace Rawaq.Application.Abstractions.MasterData;

/// <summary>An active public-site project (front end shape <c>SiteProject</c>).</summary>
public sealed record ProjectEntry(
    Guid Id,
    string Sector,
    string Ar,
    string En,
    string CityAr,
    string CityEn,
    int Doors,
    int Year,
    string Family,
    string Color);
