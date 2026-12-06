using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>R11 input rules of a public-site project.</summary>
public sealed class SiteProjectTests
{
    private static SiteProjectDraft Draft() =>
        new("villas", "فيلا", "Villa", "القرين", "Al-Qurain", 24, 2026, "luxury", "walnut", true, 1);

    [Fact]
    public void A_valid_draft_creates_a_project_with_trimmed_values()
    {
        var project = SiteProject.Create(Draft() with { NameEn = "  Villa  " }).Value;

        Assert.Equal("Villa", project.NameEn);
        Assert.Equal("luxury", project.Family);
        Assert.Equal(24, project.Doors);
        Assert.True(project.Active);
    }

    [Fact]
    public void The_names_cities_doors_year_and_order_are_checked()
    {
        Assert.Equal(SiteProjectErrors.NameRequired, SiteProject.Validate(Draft() with { NameAr = " " }).Error);
        Assert.Equal(SiteProjectErrors.NameRequired, SiteProject.Validate(Draft() with { NameEn = new string('a', 121) }).Error);
        Assert.Equal(SiteProjectErrors.CityRequired, SiteProject.Validate(Draft() with { CityEn = "" }).Error);
        Assert.Equal(SiteProjectErrors.DoorsInvalid, SiteProject.Validate(Draft() with { Doors = 0 }).Error);
        Assert.Equal(SiteProjectErrors.YearInvalid, SiteProject.Validate(Draft() with { Year = 1999 }).Error);
        Assert.Equal(SiteProjectErrors.YearInvalid, SiteProject.Validate(Draft() with { Year = 2101 }).Error);
        Assert.Equal(SiteProjectErrors.OrderInvalid, SiteProject.Validate(Draft() with { Order = -1 }).Error);
        Assert.Equal(SiteProjectErrors.UnknownReference, SiteProject.Validate(Draft() with { Color = " " }).Error);
        Assert.True(SiteProject.Validate(Draft() with { Year = 2000 }).IsSuccess);
        Assert.True(SiteProject.Validate(Draft() with { Year = 2100 }).IsSuccess);
    }

    [Fact]
    public void Update_replaces_every_field()
    {
        var project = SiteProject.Create(Draft()).Value;

        var result = project.Update(Draft() with { Sector = "hotels", Doors = 99, Active = false, Order = 5 });

        Assert.True(result.IsSuccess);
        Assert.Equal("hotels", project.Sector);
        Assert.Equal(99, project.Doors);
        Assert.False(project.Active);
        Assert.Equal(5, project.SortOrder);
    }
}
