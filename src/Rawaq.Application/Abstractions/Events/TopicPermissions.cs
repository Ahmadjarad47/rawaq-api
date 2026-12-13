namespace Rawaq.Application.Abstractions.Events;

/// <summary>
/// The broadcast permission of every SSE topic (spec 00 section 4.3). A null permission means any signed-in user.
/// A topic that is not listed here cannot be mapped.
/// </summary>
public static class TopicPermissions
{
    private static readonly Dictionary<string, string?> Table = new(StringComparer.Ordinal)
    {
        ["users"] = "users.view",
        ["roles"] = "users.view",
        ["sessions"] = "users.view",
        ["lookups"] = null,
        ["settings"] = null,
        ["site-projects"] = null,
        ["products"] = null,
        ["cost-profiles"] = "accounting.view",
        ["boms"] = "bom.view",
        ["customers"] = "customers.view",
        ["contacts"] = "contacts.view",
        ["activities"] = "dashboard.view",
        ["quotes"] = "quotes.view",
        ["orders"] = "orders.view",
        ["projects"] = "orders.view",
        ["contractor-pricing"] = "orders.view",
        ["stock"] = "stock.view",
        ["stock-moves"] = "stock.view",
        ["vouchers"] = "vouchers.view",
        ["purchase-orders"] = "purchasing.view",
        ["stations"] = "production.view",
        ["inspections"] = "quality.view",
        ["teams"] = "delivery.view",
        ["jobs"] = "delivery.view",
        ["surveys"] = "quotes.view",
        ["notifications"] = null,
        ["messages"] = "customers.view",
        ["message-templates"] = null,
        ["cost-changes"] = "accounting.view",
        ["door-units"] = "aftersales.view",
        ["service-tickets"] = "aftersales.view",
        ["reviews"] = "aftersales.view",
        ["holidays"] = "delivery.view",
        // Part 15: the id of a files event is the OWNER of the attachments (an order, a job...), nothing else; any signed-in user.
        ["files"] = null,
    };

    public static bool IsKnown(string topic) => Table.ContainsKey(topic);

    /// <summary>The permission required to receive the topic, or null when any signed-in user may.</summary>
    public static string? PermissionFor(string topic) =>
        Table.TryGetValue(topic, out var permission) ? permission : throw new InvalidOperationException($"Unknown topic '{topic}'.");
}
