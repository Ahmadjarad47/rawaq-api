using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>The reminder that was queued (or, for a repeat of the same one, found): the message, its channel and status, the wa.me link, the reminders sent so far and the quote version (the ETag).</summary>
public sealed record RemindQuoteResponse(Guid MessageId, string Channel, MessageStatus Status, string? WaLink, int RemindersSent, uint Version);
