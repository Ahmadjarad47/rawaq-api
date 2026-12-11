namespace Rawaq.Api.Endpoints.Sales.Quotes.Common;

/// <summary>The WhatsApp reminder (spec 22 R9): the language of the message, <c>ar</c> or <c>en</c> (missing: the customer message language of the settings).</summary>
public sealed record RemindRequest(string? Lang);
