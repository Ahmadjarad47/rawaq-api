namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateQuotes;

/// <summary>Quote follow-up settings (part 22, R16): <c>quoteValidDays</c> 1..90, <c>quoteFollowupDays</c> 1..30, <c>quoteExpiringDays</c> 0..14, <c>quoteReminderMax</c> 0..5.</summary>
public sealed record UpdateQuotesRequest(int QuoteValidDays, int QuoteFollowupDays, int QuoteExpiringDays, int QuoteReminderMax);
