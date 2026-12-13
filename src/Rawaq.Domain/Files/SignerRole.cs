namespace Rawaq.Domain.Files;

/// <summary>Who signed (spec 15 R12): the customer, the technician of the job or the storekeeper who handed the goods over.</summary>
public enum SignerRole
{
    Customer,
    Technician,
    Storekeeper,
}
