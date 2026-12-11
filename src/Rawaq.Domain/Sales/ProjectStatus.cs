namespace Rawaq.Domain.Sales;

/// <summary>Contract project state (kebab-case text in JSON and the database: <c>handed-over</c>), spec 20 section 2.1.</summary>
public enum ProjectStatus
{
    Active = 0,
    HandedOver = 1,
    Closed = 2,
}
