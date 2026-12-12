namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>
/// The filters of the service ticket list. <c>Status</c> is <c>open</c>, <c>scheduled</c>, <c>done</c>, <c>closed</c>, <c>cancelled</c> or <c>all</c> (the default); <c>From</c> and <c>To</c> bound the visit date (inclusive);
/// <c>InWarranty</c> true or false; <c>Q</c> searches the number, the contact name and phone, the customer name and the door code.
/// </summary>
public sealed record ServiceTicketFilter(string? Status, Guid? TeamId, DateOnly? From, DateOnly? To, bool? InWarranty, string? Q)
{
    public static readonly IReadOnlyList<string> Statuses = ["open", "scheduled", "done", "closed", "cancelled", "all"];
}
