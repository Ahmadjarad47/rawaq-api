namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>The site survey a quote was made from (spec 21 R14): its id and number.</summary>
public sealed record QuoteSurveyRef(Guid Id, string No);
