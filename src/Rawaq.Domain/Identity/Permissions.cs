using System.Collections.Frozen;

namespace Rawaq.Domain.Identity;

/// <summary>
/// The 108 permission keys: 18 modules x 6 actions, in the front end's order (<c>PERM_MODULES</c> x <c>PERM_ACTIONS</c>).
/// A key is <c>module.action</c> (<c>orders.view</c>); its bit in a <see cref="PermissionMask"/> is <c>moduleIndex * 6 + actionIndex</c>.
/// </summary>
public static class Permissions
{
    public const string UsersView = "users.view";
    public const string UsersCreate = "users.create";
    public const string UsersEdit = "users.edit";
    public const string UsersDelete = "users.delete";
    public const string UsersApprove = "users.approve";
    public const string UsersExport = "users.export";

    public const string DashboardView = "dashboard.view";

    public const string QuotesView = "quotes.view";
    public const string QuotesEdit = "quotes.edit";
    public const string QuotesDelete = "quotes.delete";

    public const string OrdersView = "orders.view";
    public const string OrdersCreate = "orders.create";
    public const string OrdersEdit = "orders.edit";
    public const string OrdersDelete = "orders.delete";
    public const string OrdersExport = "orders.export";

    public const string CustomersView = "customers.view";
    public const string CustomersCreate = "customers.create";
    public const string CustomersEdit = "customers.edit";
    public const string CustomersDelete = "customers.delete";
    public const string CustomersExport = "customers.export";

    public const string ContactsView = "contacts.view";
    public const string ContactsCreate = "contacts.create";
    public const string ContactsEdit = "contacts.edit";
    public const string ContactsDelete = "contacts.delete";
    public const string ContactsExport = "contacts.export";

    public const string SetupView = "setup.view";
    public const string SetupCreate = "setup.create";
    public const string SetupEdit = "setup.edit";
    public const string SetupDelete = "setup.delete";

    public const string CatalogCreate = "catalog.create";
    public const string CatalogEdit = "catalog.edit";
    public const string CatalogDelete = "catalog.delete";

    public const string AccountingView = "accounting.view";
    public const string AccountingCreate = "accounting.create";
    public const string AccountingEdit = "accounting.edit";
    public const string AccountingDelete = "accounting.delete";

    public const string BomView = "bom.view";
    public const string BomCreate = "bom.create";
    public const string BomEdit = "bom.edit";
    public const string BomDelete = "bom.delete";

    public const string StockView = "stock.view";
    public const string StockCreate = "stock.create";
    public const string StockEdit = "stock.edit";
    public const string StockDelete = "stock.delete";
    public const string StockExport = "stock.export";

    public const string VouchersView = "vouchers.view";
    public const string VouchersCreate = "vouchers.create";
    public const string VouchersEdit = "vouchers.edit";
    public const string VouchersDelete = "vouchers.delete";
    public const string VouchersApprove = "vouchers.approve";

    public const string PurchasingView = "purchasing.view";
    public const string PurchasingCreate = "purchasing.create";
    public const string PurchasingEdit = "purchasing.edit";
    public const string PurchasingDelete = "purchasing.delete";
    public const string PurchasingApprove = "purchasing.approve";

    public const string ProductionView = "production.view";
    public const string ProductionCreate = "production.create";
    public const string ProductionEdit = "production.edit";
    public const string ProductionDelete = "production.delete";

    public const string QualityView = "quality.view";
    public const string QualityCreate = "quality.create";

    public const string DeliveryView = "delivery.view";
    public const string DeliveryCreate = "delivery.create";
    public const string DeliveryEdit = "delivery.edit";
    public const string DeliveryDelete = "delivery.delete";

    // Part 11 (management assistant): view = use the chat (own conversations), approve = the usage report of everyone.
    public const string AssistantView = "assistant.view";
    public const string AssistantApprove = "assistant.approve";

    // Part 19 (after-sales): the only module added by parts 18-26. Appended at the END of Modules so no existing bit moves (bits 102..107).
    public const string AftersalesView = "aftersales.view";
    public const string AftersalesCreate = "aftersales.create";
    public const string AftersalesEdit = "aftersales.edit";
    public const string AftersalesDelete = "aftersales.delete";

    public static readonly IReadOnlyList<string> Modules =
    [
        "dashboard", "quotes", "orders", "customers", "catalog", "contacts", "stock", "bom",
        "purchasing", "vouchers", "production", "quality", "delivery", "accounting", "assistant", "users", "setup",
        "aftersales",
    ];

    public static readonly IReadOnlyList<string> Actions = ["view", "create", "edit", "delete", "approve", "export"];

    /// <summary>Every key, ordered by bit.</summary>
    public static readonly IReadOnlyList<string> All = [.. Modules.SelectMany(m => Actions.Select(a => $"{m}.{a}"))];

    private static readonly FrozenDictionary<string, int> Bits =
        All.Select((key, index) => (key, index)).ToFrozenDictionary(p => p.key, p => p.index, StringComparer.Ordinal);

    /// <summary>Regular expression equal to the CHECK constraint on stored permission keys.</summary>
    public static readonly string KeyPattern = $"^({string.Join('|', Modules)})[.]({string.Join('|', Actions)})$";

    public static bool IsKnown(string? key) => key is not null && Bits.ContainsKey(key);

    /// <summary>The bit of a known key; throws for an unknown one.</summary>
    public static int BitOf(string key) =>
        Bits.TryGetValue(key, out var bit) ? bit : throw new ArgumentException($"Unknown permission '{key}'.", nameof(key));

    public static bool TryBitOf(string? key, out int bit)
    {
        bit = -1;
        return key is not null && Bits.TryGetValue(key, out bit);
    }

    public static string Key(string module, string action) => $"{module}.{action}";
}
