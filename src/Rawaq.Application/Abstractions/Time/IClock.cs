namespace Rawaq.Application.Abstractions.Time;

/// <summary>
/// The only source of "now" and "today". <see cref="Today"/> is the business date in Asia/Kuwait; pass it to SQL as a
/// parameter (<c>@today</c>), never use <c>now()</c> inside a query.
/// </summary>
public interface IClock
{
    /// <summary>The current instant, offset zero (UTC).</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>The current business date in Asia/Kuwait.</summary>
    DateOnly Today { get; }
}
