using Rawaq.Domain.Common;

namespace Rawaq.Domain.MasterData;

/// <summary>
/// A project shown on the public site (<c>masterdata.site_projects</c>). Sector, family and colour are lookup codes (pinned-kind
/// foreign keys). The site draws the door from the family and the colour, so there are no images.
/// </summary>
public sealed class SiteProject : AuditableEntity
{
    public const int NameMaxLength = 120;

    private SiteProject()
    {
    }

    public string Sector { get; private set; } = string.Empty;

    public string NameAr { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string CityAr { get; private set; } = string.Empty;

    public string CityEn { get; private set; } = string.Empty;

    public int Doors { get; private set; }

    public int Year { get; private set; }

    public string Family { get; private set; } = string.Empty;

    public string Color { get; private set; } = string.Empty;

    public bool Active { get; private set; }

    public int SortOrder { get; private set; }

    public static Result Validate(SiteProjectDraft d)
    {
        if (!NameFits(d.NameAr) || !NameFits(d.NameEn))
        {
            return SiteProjectErrors.NameRequired;
        }

        if (!NameFits(d.CityAr) || !NameFits(d.CityEn))
        {
            return SiteProjectErrors.CityRequired;
        }

        if (d.Doors <= 0)
        {
            return SiteProjectErrors.DoorsInvalid;
        }

        if (d.Year is < 2000 or > 2100)
        {
            return SiteProjectErrors.YearInvalid;
        }

        if (d.Order < 0)
        {
            return SiteProjectErrors.OrderInvalid;
        }

        return string.IsNullOrWhiteSpace(d.Sector) || string.IsNullOrWhiteSpace(d.Family) || string.IsNullOrWhiteSpace(d.Color)
            ? SiteProjectErrors.UnknownReference
            : Result.Success();
    }

    public static Result<SiteProject> Create(SiteProjectDraft draft)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var project = new SiteProject();
        project.Assign(draft);
        return project;
    }

    public Result Update(SiteProjectDraft draft)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid;
        }

        Assign(draft);
        return Result.Success();
    }

    private static bool NameFits(string? text) => text?.Trim().Length is > 0 and <= NameMaxLength;

    private void Assign(SiteProjectDraft d)
    {
        Sector = d.Sector.Trim();
        NameAr = d.NameAr.Trim();
        NameEn = d.NameEn.Trim();
        CityAr = d.CityAr.Trim();
        CityEn = d.CityEn.Trim();
        Doors = d.Doors;
        Year = d.Year;
        Family = d.Family.Trim();
        Color = d.Color.Trim();
        Active = d.Active;
        SortOrder = d.Order;
    }
}
