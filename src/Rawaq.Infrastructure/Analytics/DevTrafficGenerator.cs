using System.Globalization;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Analytics.Hits.Commands.IngestHit;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>
/// Development only (<c>Analytics:DevTraffic=true</c>, off by default): posts simulated visits through the real ingestion command (validation, Redis, the queue and the batch writer),
/// so the dashboard works without real visitors. Ported from the front end <c>createSimulator</c>: the same weights, the evening-peaking hour curve and Poisson arrivals.
/// </summary>
public sealed partial class DevTrafficGenerator(IServiceScopeFactory scopes, IClock clock, IOptions<AnalyticsOptions> options, ILogger<DevTrafficGenerator> logger) : BackgroundService
{
    private const int MaxSessions = 300;

    private static readonly (string Key, int Weight)[] Sources = [("google", 34), ("instagram", 24), ("direct", 18), ("whatsapp", 12), ("tiktok", 8), ("referral", 4)];
    private static readonly (string Key, int Weight)[] Devices = [("mobile", 68), ("desktop", 26), ("tablet", 6)];
    private static readonly (string Key, int Weight)[] Regions = [("hawalli", 24), ("capital", 22), ("farwaniya", 18), ("ahmadi", 16), ("mubarak", 11), ("jahra", 9)];
    private static readonly (string Key, int Weight)[] Steps = [("visit", 50), ("catalog", 28), ("configurator", 14), ("quote", 6), ("order", 2)];

    private static readonly Dictionary<string, string[]> StepPages = new()
    {
        ["visit"] = ["home", "home", "home", "projects", "about", "contact"],
        ["catalog"] = ["doors", "door", "door"],
        ["configurator"] = ["configurator"],
        ["quote"] = ["quote"],
        ["order"] = ["quote"],
    };

    /// <summary>Relative traffic by hour of day (Kuwait browsing peaks in the evening).</summary>
    private static readonly double[] HourCurve =
        [0.25, 0.15, 0.1, 0.08, 0.08, 0.12, 0.25, 0.45, 0.6, 0.7, 0.75, 0.8, 0.7, 0.65, 0.7, 0.75, 0.85, 0.95, 1, 1, 0.95, 0.85, 0.6, 0.4];

    private readonly List<string> _sessions = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.DevTraffic)
        {
            return;
        }

        LogStarted(logger);
        var random = new Random(47);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var hour = KuwaitTime.HourOf(clock.UtcNow);
                var rate = Math.Max(0.2, Math.Round(18 + (52 * HourCurve[hour])) / 30);
                var delay = TimeSpan.FromSeconds(-Math.Log(1 - random.NextDouble()) / rate);
                await Task.Delay(delay, stoppingToken);

                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ISender>().Send(new IngestHitCommand(NextBody(random), false), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogFailed(logger, ex);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    private string NextBody(Random random)
    {
        var step = Pick(random, Steps);
        var pages = StepPages[step];
        var page = pages[random.Next(pages.Length)];
        var startsSession = _sessions.Count == 0 || random.NextDouble() < (step == "visit" ? 0.62 : 0.12);
        string session;
        if (startsSession)
        {
            session = Guid.NewGuid().ToString("N");
            _sessions.Add(session);
            if (_sessions.Count > MaxSessions)
            {
                _sessions.RemoveAt(0);
            }
        }
        else
        {
            session = _sessions[random.Next(_sessions.Count)];
        }

        return string.Create(CultureInfo.InvariantCulture,
            $$"""{"sessionId":"{{session}}","page":"{{page}}","source":"{{Pick(random, Sources)}}","device":"{{Pick(random, Devices)}}","step":"{{step}}","region":"{{Pick(random, Regions)}}"}""");
    }

    private static string Pick(Random random, (string Key, int Weight)[] weights)
    {
        var x = random.NextDouble() * weights.Sum(w => w.Weight);
        foreach (var (key, weight) in weights)
        {
            x -= weight;
            if (x < 0)
            {
                return key;
            }
        }

        return weights[^1].Key;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The development traffic generator is ON (Analytics:DevTraffic)")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The development traffic generator failed to post a hit")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
