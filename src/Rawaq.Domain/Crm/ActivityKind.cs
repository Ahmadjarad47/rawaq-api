namespace Rawaq.Domain.Crm;

/// <summary>What an activity line is about (kebab-case text in JSON and the database). The old front end used <c>pay</c>; it is <c>payment</c> now.</summary>
public enum ActivityKind
{
    Order = 0,
    Stage = 1,
    Payment = 2,
    Quote = 3,
    Customer = 4,
    Stock = 5,
    Production = 6,
    Quality = 7,
    Delivery = 8,
    Survey = 9,
    Project = 10,
    Service = 11,
}
