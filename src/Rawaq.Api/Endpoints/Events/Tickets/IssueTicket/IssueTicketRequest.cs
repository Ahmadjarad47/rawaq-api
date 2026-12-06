namespace Rawaq.Api.Endpoints.Events.Tickets.IssueTicket;

/// <summary>Optional body: <c>scope</c> is <c>events</c> (default) or <c>analytics</c>.</summary>
public sealed record IssueTicketRequest(string? Scope);
