using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>One role the system always has (spec 01 section 9), ported from the front end <c>seedRoles()</c>.</summary>
public sealed record RoleSeed(string Code, string Name, string NameEn, string Description, string Color, bool IsSystem, IReadOnlyList<string> Permissions);

public static class SeedRoleCatalog
{
    private static readonly string[] AllModules = [.. Permissions.Modules];
    private static readonly string[] WithoutUsers = [.. AllModules.Where(m => m != "users")];

    public static IReadOnlyList<RoleSeed> Roles { get; } =
    [
        new("owner", "مالك النظام", "Owner", "صلاحيات كاملة على كل الوحدات وإدارة المستخدمين", "#1C1C1A", true, Permissions.All),
        new("manager", "مدير", "Manager", "إدارة العمليات اليومية واعتماد المستندات دون إدارة المستخدمين", "#3e7eb6", false,
            [.. Grant(WithoutUsers, Permissions.Actions), Permissions.UsersView]),
        new("sales", "مبيعات", "Sales", "عروض الأسعار والطلبات والعملاء والكتالوج", "#2f8a62", false,
            [.. Grant(["quotes", "orders", "customers", "contacts"], ["view", "create", "edit", "export"]), .. Grant(["dashboard", "catalog", "delivery"], ["view"])]),
        new("factory", "مصنع", "Factory", "المخزون وقوائم المواد والإنتاج والجودة", "#d69a2d", false,
            [
                .. Grant(["stock", "bom", "production", "quality", "vouchers"], ["view", "create", "edit"]),
                .. Grant(["dashboard", "orders", "purchasing", "delivery", "catalog"], ["view"]),
                "quality.approve",
                "stock.export",
            ]),
        new("accountant", "محاسب", "Accountant", "المحاسبة والسندات والمشتريات والتقارير المالية", "#7a5ea8", false,
            [
                .. Grant(["accounting", "vouchers", "purchasing"], ["view", "create", "edit", "approve", "export"]),
                .. Grant(["dashboard", "orders", "customers", "quotes"], ["view"]),
                "orders.export",
                "customers.export",
                // The item pickers of vouchers and purchase orders read the stock items and the bills of materials.
                "stock.view",
                "bom.view",
            ]),
        new("installer", "فني تركيب", "Installer", "جداول التسليم والتركيب وفحوصات الموقع", "#c8493d", false,
            [.. Grant(["delivery"], ["view", "edit"]), .. Grant(["dashboard", "orders", "contacts"], ["view"]), "quality.view", "quality.create"]),
        new("viewer", "مشاهد", "Viewer", "اطلاع فقط على معظم الوحدات", "#7b7476", false,
            Grant(WithoutUsers.Where(m => m != "accounting"), ["view"])),

        // Part 16: the field technician of the technician app (part 17): their jobs and visits, the status of a job, the outcome of a visit.
        new("technician", "فني ميداني", "Field technician", "تطبيق الفني: مهامه وزياراته، تغيير حالة المهمة وإنجاز الزيارة", "#4f7f6a", false,
            Grant(["delivery", "aftersales"], ["view", "edit"])),
    ];

    private static List<string> Grant(IEnumerable<string> modules, IEnumerable<string> actions) =>
        [.. modules.SelectMany(m => actions.Select(a => Permissions.Key(m, a)))];
}
