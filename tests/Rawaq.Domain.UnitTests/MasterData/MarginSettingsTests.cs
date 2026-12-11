using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>R15 (part 23): the margin watch settings and the rules they report as failedRules.</summary>
public sealed class MarginSettingsTests
{
    private static AppSettings Seeded() => AppSettings.Create(
        new SizeLimits(60, 120, 180, 260), [], new("+965 2290 0000", "96522900000", "sales@rawaq-kuwait.example"), new([0, 1, 2, 3, 4], 8m)).Value;

    [Fact]
    public void The_defaults_are_25_percent_30_days_and_cost_from_receipt()
    {
        var margin = Seeded().Margin;

        Assert.Equal(new MarginSettings(25m, 30, true), margin);
        Assert.Equal(MarginSettings.Defaults, margin);
    }

    [Theory]
    [InlineData(-0.01, 30, "min")]
    [InlineData(90.01, 30, "min")]
    [InlineData(95, 30, "min")]
    [InlineData(25.123, 30, "min")]
    [InlineData(25, 0, "lookback")]
    [InlineData(25, 366, "lookback")]
    public void R15_the_limit_is_0_to_90_with_two_decimals_and_the_window_1_to_365_days(double min, int lookback, string rule) =>
        Assert.Equal([rule], AppSettings.FailedMarginRules(new MarginSettings((decimal)min, lookback, true)));

    [Fact]
    public void R15_a_valid_update_is_stored_and_an_invalid_one_changes_nothing()
    {
        var settings = Seeded();

        Assert.True(settings.UpdateMargin(new MarginSettings(35m, 60, false)).IsSuccess);
        Assert.Equal(new MarginSettings(35m, 60, false), settings.Margin);

        var refused = settings.UpdateMargin(new MarginSettings(95m, 0, true));

        Assert.True(refused.IsFailure);
        Assert.Equal("Settings.MarginInvalid", refused.Error.Code);
        Assert.Equal(new MarginSettings(35m, 60, false), settings.Margin);
    }
}
