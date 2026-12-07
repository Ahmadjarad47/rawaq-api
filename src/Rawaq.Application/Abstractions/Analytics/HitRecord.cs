namespace Rawaq.Application.Abstractions.Analytics;

/// <summary>A validated page view: the server time (<c>At</c>, its Kuwait <c>Day</c> and <c>Hour</c>) and the values of the contract. No IP and no user agent exist here.</summary>
public sealed record HitRecord(
    Guid Id,
    DateTimeOffset At,
    DateOnly Day,
    int Hour,
    string SessionId,
    string Page,
    string Source,
    string Device,
    string Region,
    string Step);
