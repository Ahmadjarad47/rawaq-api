using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>R9 and R10 and the contact rules: the settings document and the rules it reports as failedRules.</summary>
public sealed class AppSettingsTests
{
    private static AppSettings Seeded() => AppSettings.Create(
        MasterDataSeedCatalog(), [new(80, 200), new(120, 240)], new("+965 2290 0000", "96522900000", "sales@rawaq-kuwait.example"), new([0, 1, 2, 3, 4], 8m)).Value;

    private static SizeLimits MasterDataSeedCatalog() => new(60, 120, 180, 260);

    [Fact]
    public void The_document_has_the_fixed_id_and_exposes_its_three_parts()
    {
        var settings = Seeded();

        Assert.Equal(AppSettings.SingletonId, settings.Id);
        Assert.Equal(new SizeLimits(60, 120, 180, 260), settings.Sizes);
        Assert.Equal(2, settings.Presets.Count);
        Assert.Equal("96522900000", settings.Contact.Whatsapp);
        Assert.Equal([0, 1, 2, 3, 4], settings.Production.WorkingDays);
        Assert.Equal(8m, settings.Production.HoursPerDay);
    }

    [Theory]
    [InlineData(0, 120, 180, 260, "range")]
    [InlineData(60, 0, 180, 260, "range")]
    [InlineData(60, 120, -1, 260, "range")]
    [InlineData(120, 120, 180, 260, "order")]
    [InlineData(60, 120, 260, 180, "order")]
    public void R9_the_limits_must_be_positive_and_ordered(int minW, int maxW, int minH, int maxH, string rule) =>
        Assert.Equal([rule], AppSettings.FailedSizeRules(new(minW, maxW, minH, maxH), []));

    [Fact]
    public void R9_every_ready_made_size_must_be_inside_the_limits_and_there_are_at_most_twenty()
    {
        var limits = new SizeLimits(60, 120, 180, 260);

        Assert.Equal(["preset"], AppSettings.FailedSizeRules(limits, [new(80, 200), new(121, 200)]));
        Assert.Equal(["preset"], AppSettings.FailedSizeRules(limits, [new(80, 179)]));
        Assert.Empty(AppSettings.FailedSizeRules(limits, [new(60, 180), new(120, 260)]));
        Assert.Equal(["count"], AppSettings.FailedSizeRules(limits, [.. Enumerable.Repeat(new SizePreset(90, 210), 21)]));
        Assert.Empty(AppSettings.FailedSizeRules(limits, [.. Enumerable.Repeat(new SizePreset(90, 210), 20)]));
    }

    [Fact]
    public void A_failed_change_returns_the_error_with_its_rules_and_changes_nothing()
    {
        var settings = Seeded();

        var result = settings.UpdateSizes(new(120, 60, 180, 260), []);

        Assert.Equal("Settings.SizesInvalid", result.Error.Code);
        Assert.Equal("order", Assert.Single((IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!));
        Assert.Equal(60, settings.MinW);
        Assert.Equal(2, settings.Presets.Count);
    }

    [Fact]
    public void R10_working_days_are_zero_to_six_without_repeats_and_at_least_one()
    {
        Assert.Equal(["days"], AppSettings.FailedProductionRules(new([0, 1, 1], 8m)));
        Assert.Equal(["days"], AppSettings.FailedProductionRules(new([0, 7], 8m)));
        Assert.Equal(["days"], AppSettings.FailedProductionRules(new([-1], 8m)));
        Assert.Equal(["days"], AppSettings.FailedProductionRules(new([], 8m)));
        Assert.Equal(["days"], AppSettings.FailedProductionRules(new([0, 1, 2, 3, 4, 5, 6, 0], 8m)));
        Assert.Empty(AppSettings.FailedProductionRules(new([0, 1, 2, 3, 4, 5, 6], 24m)));
    }

    [Theory]
    [InlineData(0.9)]
    [InlineData(24.5)]
    [InlineData(8.25)]
    public void R10_hours_are_one_to_twenty_four_with_one_decimal(double hours) =>
        Assert.Equal(["hours"], AppSettings.FailedProductionRules(new([0], (decimal)hours)));

    [Fact]
    public void Working_days_are_stored_sorted()
    {
        var settings = Seeded();

        Assert.True(settings.UpdateProduction(new([6, 0, 3], 9.5m)).IsSuccess);

        Assert.Equal([0, 3, 6], settings.Production.WorkingDays);
        Assert.Equal(9.5m, settings.HoursPerDay);
    }

    [Fact]
    public void The_contact_rules_check_phone_whatsapp_digits_and_email()
    {
        Assert.Empty(AppSettings.FailedContactRules(new("+965 2290 0000", "96522900000", "a@b.example")));
        Assert.Equal(["phone"], AppSettings.FailedContactRules(new("1234", "96522900000", "a@b.example")));
        Assert.Equal(["whatsapp"], AppSettings.FailedContactRules(new("+965 2290 0000", "+96522900000", "a@b.example")));
        Assert.Equal(["whatsapp"], AppSettings.FailedContactRules(new("+965 2290 0000", "1234567", "a@b.example")));
        Assert.Equal(["email"], AppSettings.FailedContactRules(new("+965 2290 0000", "96522900000", "not-an-email")));
        Assert.Equal(["phone", "whatsapp", "email"], AppSettings.FailedContactRules(new("", "", "")));
    }

    [Fact]
    public void R16_the_quote_settings_start_at_the_defaults_and_are_edited_whole()
    {
        var settings = Seeded();

        Assert.Equal(new QuoteSettings(14, 2, 3, 2), settings.Quotes);
        Assert.True(settings.UpdateQuotes(new QuoteSettings(30, 5, 0, 5)).IsSuccess);
        Assert.Equal(new QuoteSettings(30, 5, 0, 5), settings.Quotes);
    }

    [Theory]
    [InlineData(0, 2, 3, 2, "quoteValidDays")]
    [InlineData(91, 2, 3, 2, "quoteValidDays")]
    [InlineData(14, 0, 3, 2, "quoteFollowupDays")]
    [InlineData(14, 31, 3, 2, "quoteFollowupDays")]
    [InlineData(14, 2, -1, 2, "quoteExpiringDays")]
    [InlineData(14, 2, 15, 2, "quoteExpiringDays")]
    [InlineData(14, 2, 3, -1, "quoteReminderMax")]
    [InlineData(14, 2, 3, 6, "quoteReminderMax")]
    public void R16_a_quote_setting_out_of_range_is_refused_and_named(int valid, int follow, int expiring, int max, string rule)
    {
        var settings = Seeded();

        var result = settings.UpdateQuotes(new QuoteSettings(valid, follow, expiring, max));

        Assert.True(result.IsFailure);
        Assert.Equal("Settings.QuotesInvalid", result.Error.Code);
        Assert.Equal([rule], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
        Assert.Equal(QuoteSettings.Defaults, settings.Quotes);
    }
}
