namespace Rawaq.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL schema per business module (see docs/architecture/SYSTEM-DESIGN.md §4.1).
/// Used as <c>builder.ToTable("projects", Schemas.Organization)</c> in entity configurations.
/// </summary>
public static class Schemas
{
    public const string Organization = "org";
    public const string Bom = "bom";
    public const string Production = "production";
    public const string Procurement = "procurement";
    public const string Inventory = "inventory";
    public const string People = "people";
    public const string CustomFields = "custom";
}
