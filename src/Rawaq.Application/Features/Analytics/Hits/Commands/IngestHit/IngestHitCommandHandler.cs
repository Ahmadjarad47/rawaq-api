using System.Text.Json;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Analytics;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Analytics.Common;
using Rawaq.Domain.Analytics;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Analytics.Hits.Commands.IngestHit;

/// <summary>
/// Validates the hit (R2), stamps it with the server time, applies it to the live state in Redis (one round trip) and queues the row for the batch writer (R6).
/// A Redis failure is logged and the row is still queued (its <c>new_session</c> is then false); the request never fails because of it.
/// </summary>
internal sealed partial class IngestHitCommandHandler(IAnalyticsLiveState live, IPageHitSink sink, IClock clock, ILogger<IngestHitCommandHandler> logger)
    : ICommandHandler<IngestHitCommand>
{
    public async ValueTask<Result> Handle(IngestHitCommand command, CancellationToken cancellationToken)
    {
        if (command.Suppressed)
        {
            return Result.Success();
        }

        var parsed = Parse(command.Body);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var (sessionId, page, source, device, step, region) = parsed.Value;
        var now = clock.UtcNow;
        var hit = new HitRecord(Guid.CreateVersion7(now), now, KuwaitTime.DayOf(now), KuwaitTime.HourOf(now), sessionId, page, source, device, region, step);

        var newSession = false;
        try
        {
            newSession = await live.RecordAsync(hit, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogLiveStateFailed(logger, ex);
        }

        if (!sink.TryWrite(hit, newSession))
        {
            LogDropped(logger);
        }

        return Result.Success();
    }

    /// <summary>R1 and R2: the body is a JSON object; unknown members (a client <c>at</c> included) are ignored; <c>region</c> is optional.</summary>
    private static Result<(string SessionId, string Page, string Source, string Device, string Step, string Region)> Parse(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return AnalyticsErrors.InvalidBody;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return AnalyticsErrors.InvalidBody;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return AnalyticsErrors.InvalidBody;
            }

            var root = document.RootElement;
            var sessionId = Text(root, "sessionId");
            var page = Text(root, "page");
            var source = Text(root, "source");
            var device = Text(root, "device");
            var step = Text(root, "step");
            var regionPresent = root.TryGetProperty("region", out var regionElement) && regionElement.ValueKind != JsonValueKind.Null;
            var region = regionPresent ? (regionElement.ValueKind == JsonValueKind.String ? regionElement.GetString() : "\0") : AnalyticsKeys.UnknownRegion;

            if (!AnalyticsKeys.IsSessionId(sessionId) || !AnalyticsKeys.IsPage(page) || !AnalyticsKeys.IsSource(source)
                || !AnalyticsKeys.IsDevice(device) || !AnalyticsKeys.IsFunnelStep(step) || !AnalyticsKeys.IsRegion(region))
            {
                return AnalyticsErrors.InvalidHit;
            }

            return (sessionId!, page!, source!, device!, step!, region!);
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The analytics live state failed; the hit is still queued for the database")]
    private static partial void LogLiveStateFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The page hit queue is full; a hit was dropped")]
    private static partial void LogDropped(ILogger logger);
}
