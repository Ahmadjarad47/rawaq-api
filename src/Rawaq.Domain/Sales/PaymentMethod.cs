namespace Rawaq.Domain.Sales;

/// <summary>How a payment was made (kebab-case text in JSON and the database).</summary>
public enum PaymentMethod
{
    Cash = 0,
    Knet = 1,
    Transfer = 2,
    Cheque = 3,
}
