namespace Rawaq.Application.Abstractions.Analytics;

/// <summary>The bounded in-memory queue in front of the batch writer. A full queue drops the hit (and counts it) instead of slowing the request.</summary>
public interface IPageHitSink
{
    bool TryWrite(HitRecord hit, bool newSession);
}
