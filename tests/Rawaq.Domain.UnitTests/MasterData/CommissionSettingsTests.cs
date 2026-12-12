using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>R13 (part 24): the commission rates and the rules they report as failedRules.</summary>
public sealed class CommissionSettingsTests
{
    private static AppSettings Seeded() => AppSettings.Create(
        new SizeLimits(60, 120, 180, 260), [], new("+965 2290 0000", "96522900000", "sales@rawaq-kuwait.example"), new([0, 1, 2, 3, 4], 8m)).Value;

    [Fact]
    public void The_rates_start_at_zero_which_is_off()
    {
        Assert.Equal(CommissionSettings.Defaults, Seeded().Commission);
        Assert.Equal(new CommissionSettings(0m, 0m), Seeded().Commission);
    }

    [Theory]
    [InlineData(-1, 5, "delivery")]
    [InlineData(1000, 5, "delivery")]
    [InlineData(2.0004, 5, "delivery")]
    [InlineData(2, -0.001, "installation")]
    [InlineData(2, 999.9995, "installation")]
    public void R13_each_rate_is_0_to_999_999_with_three_decimals(double delivery, double installation, string rule) =>
        Assert.Equal([rule], AppSettings.FailedCommissionRules(new CommissionSettings((decimal)delivery, (decimal)installation)));

    [Fact]
    public void R13_the_edges_are_allowed_and_both_rules_can_fail_together()
    {
        Assert.Empty(AppSettings.FailedCommissionRules(new CommissionSettings(0m, 999.999m)));
        Assert.Equal(["delivery", "installation"], AppSettings.FailedCommissionRules(new CommissionSettings(-1m, -1m)));
    }

    [Fact]
    public void R13_a_valid_update_is_stored_and_an_invalid_one_changes_nothing()
    {
        var settings = Seeded();

        Assert.True(settings.UpdateCommission(new CommissionSettings(2m, 5m)).IsSuccess);
        Assert.Equal(new CommissionSettings(2m, 5m), settings.Commission);

        var refused = settings.UpdateCommission(new CommissionSettings(-1m, 5m));

        Assert.True(refused.IsFailure);
        Assert.Equal("Settings.CommissionInvalid", refused.Error.Code);
        Assert.Equal(["delivery"], (IReadOnlyList<string>)refused.Error.Extensions!["failedRules"]!);
        Assert.Equal(new CommissionSettings(2m, 5m), settings.Commission);
    }
}
