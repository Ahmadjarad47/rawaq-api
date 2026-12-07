namespace Rawaq.Domain.Sales;

/// <summary>Where a quote request came from: the door designer (<c>configurator</c>) or the contact form (<c>contact</c>).</summary>
public enum QuoteSource
{
    Configurator = 0,
    Contact = 1,
}
