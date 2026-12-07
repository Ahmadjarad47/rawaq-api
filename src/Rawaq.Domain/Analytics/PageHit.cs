namespace Rawaq.Domain.Analytics;

/// <summary>
/// One row of <c>analytics.page_hits</c> (partitioned by month, written in batches by COPY, never edited): no key, no IP, no user agent. Read only here:
/// the list of a day for the admin (the rollup and the writer use SQL).
/// </summary>
public sealed class PageHit
{
    private PageHit()
    {
    }

    public Guid Id { get; private set; }

    public DateTimeOffset At { get; private set; }

    /// <summary>The Kuwait date of <see cref="At"/>.</summary>
    public DateOnly Day { get; private set; }

    public string SessionId { get; private set; } = string.Empty;

    public string Page { get; private set; } = string.Empty;

    public string Source { get; private set; } = string.Empty;

    public string Device { get; private set; } = string.Empty;

    public string Region { get; private set; } = string.Empty;

    public string Step { get; private set; } = string.Empty;

    public bool NewSession { get; private set; }
}
