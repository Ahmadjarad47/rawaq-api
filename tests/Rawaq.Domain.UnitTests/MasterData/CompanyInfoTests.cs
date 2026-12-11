using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>Spec 13 R10: the company section of the settings document and its failedRules.</summary>
public sealed class CompanyInfoTests
{
    private static AppSettings Seeded() => AppSettings.Create(
        new SizeLimits(60, 120, 180, 260), [], new("+965 2290 0000", "96522900000", "sales@rawaq-kuwait.example"), new([0, 1, 2, 3, 4], 8m)).Value;

    private static CompanyInfo Valid() => new("رواق للأبواب", "Rawaq Doors", "الكويت - الري", "Kuwait - Rai", " 412563 ", " شروط ", null);

    [Fact]
    public void A_new_document_starts_with_the_default_company()
    {
        var company = Seeded().Company;

        Assert.Equal(CompanyInfo.Defaults, company);
        Assert.Equal(("رواق", "Rawaq", "الكويت", "Kuwait"), (company.NameAr, company.NameEn, company.AddressAr, company.AddressEn));
        Assert.Null(company.CrNo);
    }

    [Fact]
    public void A_valid_company_is_stored_trimmed_and_blank_optional_texts_become_null()
    {
        var settings = Seeded();

        var result = settings.UpdateCompany(Valid() with { NoteEn = "   " });

        Assert.True(result.IsSuccess);
        Assert.Equal("412563", settings.Company.CrNo);
        Assert.Equal("شروط", settings.Company.NoteAr);
        Assert.Null(settings.Company.NoteEn);
    }

    [Theory]
    [InlineData("", "Rawaq")]
    [InlineData("ر", "Rawaq")]
    [InlineData("رواق", " ")]
    [InlineData("رواق", "R")]
    public void R10_both_names_need_two_to_a_hundred_and_twenty_characters(string ar, string en) =>
        Assert.Equal(["name"], AppSettings.FailedCompanyRules(Valid() with { NameAr = ar, NameEn = en }));

    [Fact]
    public void R10_the_limits_of_the_name_the_address_the_registration_and_the_note_are_inclusive()
    {
        Assert.Empty(AppSettings.FailedCompanyRules(Valid() with
        {
            NameAr = new string('ا', 120),
            NameEn = new string('a', 2),
            AddressAr = new string('ع', 300),
            CrNo = new string('1', 40),
            NoteEn = new string('n', 500),
        }));
        Assert.Equal(
            ["name", "address", "crNo", "note"],
            AppSettings.FailedCompanyRules(new(new string('ا', 121), "Rawaq", new string('ع', 301), "x", new string('1', 41), new string('n', 501), null)));
    }

    [Fact]
    public void An_invalid_company_changes_nothing_and_reports_the_failed_rules()
    {
        var settings = Seeded();

        var result = settings.UpdateCompany(Valid() with { NameAr = "" });

        Assert.Equal("Settings.CompanyInvalid", result.Error.Code);
        Assert.Equal(["name"], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
        Assert.Equal("رواق", settings.Company.NameAr);
    }
}
