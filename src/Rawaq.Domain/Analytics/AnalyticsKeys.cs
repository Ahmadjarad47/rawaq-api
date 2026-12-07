using System.Collections.Frozen;

namespace Rawaq.Domain.Analytics;

/// <summary>
/// The allowed values of a page view (spec 10 section 1.1, the front end <c>analytics.ts</c> constants). <c>unknown</c> is the region of a visitor whose
/// region the site does not know (there is no geo-IP).
/// </summary>
public static class AnalyticsKeys
{
    public const string UnknownRegion = "unknown";

    public static readonly IReadOnlyList<string> Sources = ["google", "instagram", "direct", "whatsapp", "tiktok", "referral"];

    public static readonly IReadOnlyList<string> Devices = ["mobile", "desktop", "tablet"];

    public static readonly IReadOnlyList<string> Regions = ["capital", "hawalli", "farwaniya", "ahmadi", "jahra", "mubarak", UnknownRegion];

    public static readonly IReadOnlyList<string> Pages = ["home", "doors", "door", "configurator", "projects", "about", "contact", "quote"];

    public static readonly IReadOnlyList<string> Funnel = ["visit", "catalog", "configurator", "quote", "order"];

    private static readonly FrozenSet<string> SourceSet = Sources.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> DeviceSet = Devices.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> RegionSet = Regions.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> PageSet = Pages.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> FunnelSet = Funnel.ToFrozenSet(StringComparer.Ordinal);

    public static bool IsSource(string? value) => value is not null && SourceSet.Contains(value);

    public static bool IsDevice(string? value) => value is not null && DeviceSet.Contains(value);

    public static bool IsRegion(string? value) => value is not null && RegionSet.Contains(value);

    public static bool IsPage(string? value) => value is not null && PageSet.Contains(value);

    public static bool IsFunnelStep(string? value) => value is not null && FunnelSet.Contains(value);

    /// <summary>16 to 64 characters of <c>[A-Za-z0-9_-]</c>: the random id the browser makes (never tied to a user).</summary>
    public static bool IsSessionId(string? value)
    {
        if (value is null || value.Length is < 16 or > 64)
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
            {
                return false;
            }
        }

        return true;
    }
}
