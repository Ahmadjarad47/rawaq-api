namespace Rawaq.Api.Endpoints.Sales.Quotes.Common;

/// <summary>A contact with the customer (spec 22 R2): an optional note (up to 300) and the next follow-up day (today to today + 90; missing: the default days from the settings).</summary>
public sealed record LogContactRequest(string? Note, DateOnly? NextFollowUp);
