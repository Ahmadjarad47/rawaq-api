namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>A quote source (<c>configurator</c>, <c>contact</c>, <c>survey</c>) with the quotes created, converted, lost and its win rate.</summary>
public sealed record WinLossSourceResponse(string Source, int Created, int Converted, int Lost, decimal WinRatePct);
