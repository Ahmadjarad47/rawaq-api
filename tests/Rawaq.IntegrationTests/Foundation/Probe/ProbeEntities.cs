using Rawaq.Domain.Common;

namespace Rawaq.IntegrationTests.Foundation.Probe;

/// <summary>Test-only entity (table <c>test.probe_items</c>, topic <c>products</c>) that exercises audit, ETag, cache and events.</summary>
public sealed class ProbeItem : AuditableEntity
{
    public ProbeItem()
    {
    }

    public string Name { get; set; } = string.Empty;

    /// <summary>Marked ExcludeFromAudit: must never reach audit_log.</summary>
    public string Secret { get; set; } = string.Empty;
}

/// <summary>Test-only entity mapped to topic <c>customers</c> (needs <c>customers.view</c> to be broadcast).</summary>
public sealed class ProbeRestricted : Entity
{
    public string Name { get; set; } = string.Empty;
}

/// <summary>Test-only entity mapped to topic <c>orders</c> (needs <c>orders.view</c> to be broadcast).</summary>
public sealed class ProbeOrder : Entity
{
    public string Name { get; set; } = string.Empty;
}
