namespace Rawaq.Domain.MasterData;

/// <summary>What a client sends for a public-site project.</summary>
public sealed record SiteProjectDraft(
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
    int Order);
