namespace Rawaq.Application.Abstractions.Events;

/// <summary>Single-use, 60 second tickets that authorise an EventSource (which cannot send headers).</summary>
public interface IEventTicketService
{
    Task<string> IssueAsync(Guid userId, Guid? sessionId, string scope, CancellationToken cancellationToken);

    /// <summary>Consumes the ticket (<c>GETDEL</c>). Null when missing, expired, already used or issued for another scope.</summary>
    Task<TicketInfo?> RedeemAsync(string ticket, string scope, CancellationToken cancellationToken);
}

public sealed record TicketInfo(Guid UserId, Guid? SessionId, string Scope);

public static class TicketScopes
{
    public const string Events = "events";
    public const string Analytics = "analytics";

    public static bool IsValid(string? scope) => scope is Events or Analytics;
}
