namespace Rawaq.IntegrationTests.Analytics;

/// <summary>One hit as the front end contract has it.</summary>
public sealed record OracleHit(string Id, long At, string Page, string Source, string Device, string Region, string Step, bool NewSession);

/// <summary>
/// An independent C# port of the pure reducers of the front end <c>analytics.ts</c> (<c>emptyState</c>, <c>rollTo</c>, <c>applyHit</c>, <c>applyPulse</c>): the expected state after a fixed sequence of
/// hits, to compare with the snapshot the server builds from Redis. The local day and hour are Kuwait (+03:00).
/// </summary>
public sealed class AnalyticsReducerOracle
{
    public const int BucketMs = 5000;
    public const int LiveBuckets = 72;
    public const int FeedMax = 14;

    public long At { get; private set; }

    public string Day { get; private set; } = string.Empty;

    public int Views { get; private set; }

    public int Sessions { get; private set; }

    public List<(long T, int V)> Live { get; private set; } = [];

    public int[] HourlyViews { get; } = new int[24];

    public int[] HourlySessions { get; } = new int[24];

    public Dictionary<string, int> Sources { get; } = AnalyticsApi.Sources.ToDictionary(k => k, _ => 0);

    public Dictionary<string, int> Devices { get; } = AnalyticsApi.Devices.ToDictionary(k => k, _ => 0);

    public Dictionary<string, int> Regions { get; } = AnalyticsApi.Regions.ToDictionary(k => k, _ => 0);

    public Dictionary<string, int> Pages { get; } = AnalyticsApi.Pages.ToDictionary(k => k, _ => 0);

    public Dictionary<string, int> Funnel { get; } = AnalyticsApi.Funnel.ToDictionary(k => k, _ => 0);

    public List<OracleHit> Feed { get; } = [];

    public static long BucketOf(long t) => t / BucketMs * BucketMs;

    public static DateTime Local(long t) => DateTimeOffset.FromUnixTimeMilliseconds(t).ToOffset(TimeSpan.FromHours(3)).DateTime;

    public static string DayKey(long t) => Local(t).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary><c>emptyState(now)</c>.</summary>
    public static AnalyticsReducerOracle Empty(long now)
    {
        var state = new AnalyticsReducerOracle { At = now, Day = DayKey(now) };
        var end = BucketOf(now);
        state.Live = [.. Enumerable.Range(0, LiveBuckets).Select(i => (end - ((LiveBuckets - 1 - i) * (long)BucketMs), 0))];
        return state;
    }

    /// <summary><c>rollTo(s, now)</c>: the live window ends in the bucket of <c>now</c>.</summary>
    public void RollTo(long now)
    {
        var end = BucketOf(now);
        var last = Live.Count > 0 ? Live[^1].T : end - BucketMs;
        if (end - last > LiveBuckets * BucketMs)
        {
            last = end - (LiveBuckets * BucketMs);
        }

        while (last < end)
        {
            last += BucketMs;
            Live.Add((last, 0));
        }

        if (Live.Count > LiveBuckets)
        {
            Live.RemoveRange(0, Live.Count - LiveBuckets);
        }

        At = Math.Max(At, now);
    }

    /// <summary><c>applyHit(s, h)</c> (the hits of a fixed sequence all belong to the day of the state).</summary>
    public void Apply(OracleHit h)
    {
        RollTo(h.At);
        if (DayKey(h.At) != Day)
        {
            return;
        }

        var index = Live.FindIndex(p => p.T == BucketOf(h.At));
        if (index >= 0)
        {
            Live[index] = (Live[index].T, Live[index].V + 1);
        }

        var hour = Local(h.At).Hour;
        Views++;
        HourlyViews[hour]++;
        if (h.NewSession)
        {
            Sessions++;
            HourlySessions[hour]++;
            Sources[h.Source]++;
            Devices[h.Device]++;
            Regions[h.Region]++;
        }

        Pages[h.Page]++;
        Funnel[h.Step]++;
        Feed.Insert(0, h);
        if (Feed.Count > FeedMax)
        {
            Feed.RemoveRange(FeedMax, Feed.Count - FeedMax);
        }
    }
}
