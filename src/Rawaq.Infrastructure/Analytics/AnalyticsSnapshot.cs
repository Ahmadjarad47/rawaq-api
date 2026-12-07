using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Rawaq.Domain.Analytics;
using Rawaq.Infrastructure.Events;
using StackExchange.Redis;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>The constants of the stream contract (the front end <c>analytics.ts</c>).</summary>
public static class AnalyticsContract
{
    public const int BucketMilliseconds = 5000;
    public const int LiveBuckets = 72;
    public const int ActiveHistory = 40;
    public const int FeedMax = 14;
    public const int PulseMilliseconds = 2000;
    public const int ActiveWindowMilliseconds = 300_000;
    public const int KeepAliveMilliseconds = 15_000;

    public static long BucketOf(long at) => at / BucketMilliseconds * BucketMilliseconds;

    /// <summary>JavaScript <c>Math.round</c> on a positive number.</summary>
    public static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}

/// <summary>A built <c>snapshot</c> frame body (the <c>AnalyticsState</c> JSON) and the stream position it includes: the hits after it are still to be delivered.</summary>
public sealed record AnalyticsSnapshot(string Json, StreamId LastId, long At);

/// <summary>Parses the result of the snapshot script into the <c>AnalyticsState</c> JSON of the contract: every key present, zero when unseen.</summary>
public static class AnalyticsSnapshotJson
{
    public static AnalyticsSnapshot Build(RedisResult result, long now, DateOnly day)
    {
        var parts = (RedisResult[])result!;
        var active = (int)parts[0];
        var history = ((RedisResult[])parts[1]!).Select(r => (int)r).Reverse().ToArray();
        var views = Hash(parts[2]);
        var sessions = Hash(parts[3]);
        var pages = Hash(parts[4]);
        var sources = Hash(parts[5]);
        var devices = Hash(parts[6]);
        var regions = Hash(parts[7]);
        var funnel = Hash(parts[8]);
        var hourly = Hash(parts[9]);
        var lastId = StreamId.TryParse((string?)parts[10], out var id) ? id : default;
        var feed = ((RedisResult[])parts[11]!).Select(r => (string)r!).ToList();
        var bucketParts = (RedisResult[])parts[12]!;
        var buckets = new Dictionary<long, int>();
        for (var i = 0; i + 1 < bucketParts.Length; i += 2)
        {
            buckets[long.Parse((string)bucketParts[i]!, CultureInfo.InvariantCulture)] = (int)bucketParts[i + 1];
        }

        var n = Count(sessions, "n");
        var (avg, bounce) = Gauges(n, Count(sessions, "bounced"), sessions.GetValueOrDefault("durSum"));

        var buffer = new ArrayBufferWriter<byte>(4096);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("at", now);
            writer.WriteString("day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            writer.WriteNumber("active", active);
            writer.WriteStartArray("activeHistory");
            foreach (var value in history.TakeLast(AnalyticsContract.ActiveHistory))
            {
                writer.WriteNumberValue(value);
            }

            writer.WriteEndArray();
            writer.WriteNumber("avgSessionSec", avg);
            writer.WriteNumber("bounceRate", bounce);
            writer.WriteNumber("views", Count(views, "n"));
            writer.WriteNumber("sessions", n);
            writer.WriteStartArray("live");
            var end = AnalyticsContract.BucketOf(now);
            for (var i = 0; i < AnalyticsContract.LiveBuckets; i++)
            {
                var t = end - ((AnalyticsContract.LiveBuckets - 1 - i) * (long)AnalyticsContract.BucketMilliseconds);
                writer.WriteStartObject();
                writer.WriteNumber("t", t);
                writer.WriteNumber("v", buckets.GetValueOrDefault(t));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            WriteHours(writer, "hourlyViews", hourly, "v");
            WriteHours(writer, "hourlySessions", hourly, "s");
            WriteCounts(writer, "sources", sources, AnalyticsKeys.Sources);
            WriteCounts(writer, "devices", devices, AnalyticsKeys.Devices);
            WriteCounts(writer, "regions", regions, AnalyticsKeys.Regions);
            WriteCounts(writer, "pages", pages, AnalyticsKeys.Pages);
            WriteCounts(writer, "funnel", funnel, AnalyticsKeys.Funnel);
            writer.WriteStartArray("feed");
            foreach (var hit in feed)
            {
                writer.WriteRawValue(hit, skipInputValidation: true);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return new AnalyticsSnapshot(System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan), lastId, now);
    }

    /// <summary>R11: the average session length (whole seconds) and the bounce rate (one decimal) of the sessions of the day.</summary>
    public static (int AvgSessionSec, double BounceRate) Gauges(int sessions, int bounced, double durationSum) =>
        sessions <= 0 ? (0, 0) : (AnalyticsContract.Round(durationSum / sessions), Math.Round(bounced / (double)sessions * 1000, MidpointRounding.AwayFromZero) / 10);

    public static string PulseJson(long at, int active, int avgSessionSec, double bounceRate)
    {
        var buffer = new ArrayBufferWriter<byte>(128);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("at", at);
            writer.WriteNumber("active", active);
            writer.WriteNumber("avgSessionSec", avgSessionSec);
            writer.WriteNumber("bounceRate", bounceRate);
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static int Count(Dictionary<string, double> hash, string key) => (int)Math.Round(hash.GetValueOrDefault(key));

    private static Dictionary<string, double> Hash(RedisResult result)
    {
        var flat = (RedisResult[])result!;
        var map = new Dictionary<string, double>(flat.Length / 2);
        for (var i = 0; i + 1 < flat.Length; i += 2)
        {
            map[(string)flat[i]!] = double.Parse((string)flat[i + 1]!, CultureInfo.InvariantCulture);
        }

        return map;
    }

    private static void WriteCounts(Utf8JsonWriter writer, string name, Dictionary<string, double> values, IReadOnlyList<string> keys)
    {
        writer.WriteStartObject(name);
        foreach (var key in keys)
        {
            writer.WriteNumber(key, Count(values, key));
        }

        writer.WriteEndObject();
    }

    private static void WriteHours(Utf8JsonWriter writer, string name, Dictionary<string, double> hourly, string prefix)
    {
        writer.WriteStartArray(name);
        for (var hour = 0; hour < 24; hour++)
        {
            writer.WriteNumberValue(Count(hourly, $"{prefix}:{hour:00}"));
        }

        writer.WriteEndArray();
    }
}
