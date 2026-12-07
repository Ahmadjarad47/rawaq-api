using Rawaq.Domain.Analytics;

namespace Rawaq.Domain.UnitTests.Analytics;

/// <summary>Spec 10 section 1.1 and R2: the allowed values of a page view.</summary>
public sealed class AnalyticsKeysTests
{
    [Fact]
    public void The_regions_are_the_six_areas_of_kuwait_and_unknown()
    {
        Assert.Equal(["capital", "hawalli", "farwaniya", "ahmadi", "jahra", "mubarak", "unknown"], AnalyticsKeys.Regions);
        Assert.True(AnalyticsKeys.IsRegion("unknown"));
        Assert.False(AnalyticsKeys.IsRegion("atlantis"));
        Assert.False(AnalyticsKeys.IsRegion(null));
    }

    [Theory]
    [InlineData("home", true)]
    [InlineData("quote", true)]
    [InlineData("admin", false)]
    [InlineData("Home", false)]
    [InlineData("", false)]
    public void A_page_must_be_one_of_the_eight(string page, bool valid) => Assert.Equal(valid, AnalyticsKeys.IsPage(page));

    [Theory]
    [InlineData("google", true)]
    [InlineData("tiktok", true)]
    [InlineData("myspace", false)]
    public void A_source_must_be_one_of_the_six(string source, bool valid) => Assert.Equal(valid, AnalyticsKeys.IsSource(source));

    [Theory]
    [InlineData("mobile", true)]
    [InlineData("tablet", true)]
    [InlineData("tv", false)]
    public void A_device_must_be_one_of_the_three(string device, bool valid) => Assert.Equal(valid, AnalyticsKeys.IsDevice(device));

    [Theory]
    [InlineData("visit", true)]
    [InlineData("order", true)]
    [InlineData("checkout", false)]
    public void A_funnel_step_must_be_one_of_the_five(string step, bool valid) => Assert.Equal(valid, AnalyticsKeys.IsFunnelStep(step));

    [Theory]
    [InlineData("0123456789abcdef", true)]
    [InlineData("a1b2c3d4-e5f6-4789-a012-3456789abcde", true)]
    [InlineData("abc_DEF-0123456789", true)]
    [InlineData("short", false)]
    [InlineData("0123456789abcde", false)]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0", false)]
    [InlineData("0123456789abcdef!", false)]
    [InlineData("0123456789 abcdef", false)]
    [InlineData("0123456789abcdéf", false)]
    public void A_session_id_is_16_to_64_url_safe_characters(string id, bool valid) => Assert.Equal(valid, AnalyticsKeys.IsSessionId(id));

    [Fact]
    public void A_missing_session_id_is_not_valid() => Assert.False(AnalyticsKeys.IsSessionId(null));
}
