namespace Rawaq.Domain.Sales;

/// <summary>
/// Where a quote came from: the door designer (<c>configurator</c>), the contact form (<c>contact</c>) or the conversion of a site survey (<c>survey</c>, spec 21).
/// </summary>
public enum QuoteSource
{
    Configurator = 0,
    Contact = 1,
    Survey = 2,
}
