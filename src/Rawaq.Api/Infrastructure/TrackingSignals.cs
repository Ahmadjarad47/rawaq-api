using System.Text.RegularExpressions;

namespace Rawaq.Api.Infrastructure;

/// <summary>R3: the requests that must not be counted: Do Not Track, Global Privacy Control and robots (judged on the User-Agent, which is never stored).</summary>
public static partial class TrackingSignals
{
    public static bool ShouldNotTrack(HttpRequest request) =>
        request.Headers["DNT"] == "1"
        || request.Headers["Sec-GPC"] == "1"
        || (request.Headers.UserAgent.ToString() is { Length: > 0 } agent && Robot().IsMatch(agent));

    [GeneratedRegex(@"bot\b|crawl|spider|slurp|headless|facebookexternalhit|bingpreview|lighthouse|pingdom|uptimerobot|monitor", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Robot();
}
