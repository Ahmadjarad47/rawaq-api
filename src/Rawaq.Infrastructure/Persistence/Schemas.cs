namespace Rawaq.Infrastructure.Persistence;

/// <summary>PostgreSQL schema per module (spec 00 section 2). Use as <c>ToTable("x", Schemas.Crm)</c>.</summary>
public static class Schemas
{
    public const string Public = "public";
    public const string Identity = "identity";
    public const string Outbox = "outbox";
    public const string Numbering = "numbering";
    public const string MasterData = "masterdata";
    public const string Catalog = "catalog";
    public const string Crm = "crm";
    public const string Sales = "sales";
    public const string Inventory = "inventory";
    public const string Operations = "operations";
    public const string Analytics = "analytics";
    public const string Assistant = "assistant";

    /// <summary>Part 26: the backup runs the backup container records.</summary>
    public const string Ops = "ops";
    public const string Messaging = "messaging";

    /// <summary>Part 19: door units, service tickets.</summary>
    public const string Aftersales = "aftersales";

    /// <summary>Part 15: the attachments (photos, documents, signatures).</summary>
    public const string Files = "files";
}
