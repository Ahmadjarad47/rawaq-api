using System.Globalization;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>The Redis keys of the live state (spec 10 section 2). Day keys expire after three days.</summary>
public static class AnalyticsRedisKeys
{
    public const string Stream = "rawaq:analytics";
    public const string Active = "an:active";
    public const string ActiveHistory = "an:activeHistory";
    public const string SamplerLock = "an:lock:sampler";

    public static string Day(DateOnly day, string name) => $"an:{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}:{name}";

    public static string Session(string sessionId) => $"an:s:{sessionId}";
}
