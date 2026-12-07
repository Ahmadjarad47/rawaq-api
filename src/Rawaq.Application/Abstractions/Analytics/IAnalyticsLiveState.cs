namespace Rawaq.Application.Abstractions.Analytics;

/// <summary>The live state in Redis (spec 10 section 2). One atomic script updates the counters, the session, the active set and the stream.</summary>
public interface IAnalyticsLiveState
{
    /// <summary>Applies the hit and returns whether it started a new session.</summary>
    Task<bool> RecordAsync(HitRecord hit, CancellationToken cancellationToken);
}
