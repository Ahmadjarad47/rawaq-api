namespace Rawaq.Domain.Sales;

/// <summary>Quote state (kebab-case text in JSON and the database). <c>Converted</c> is reached only by the conversion to an order.</summary>
public enum QuoteStatus
{
    New = 0,
    Contacted = 1,
    Converted = 2,
    Lost = 3,
}
