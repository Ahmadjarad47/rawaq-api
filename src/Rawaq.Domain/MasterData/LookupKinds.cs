using System.Collections.Frozen;

namespace Rawaq.Domain.MasterData;

/// <summary>
/// The lookup kinds (spec 02 section 2: nine; part 22 adds the internal <c>lost-reason</c>). Kebab-case text in the API and the database; the front end converts with one map
/// (<c>door-type</c> to <c>doorType</c>). Other parts point at a lookup by (kind, code), see the pinned-kind pattern in the README.
/// </summary>
public static class LookupKinds
{
    public const string DoorType = "door-type";
    public const string DoorFamily = "door-family";
    public const string DoorColor = "door-color";
    public const string Accessory = "accessory";
    public const string CustomerType = "customer-type";
    public const string StockCategory = "stock-category";
    public const string DefectCategory = "defect-category";
    public const string CheckItem = "check-item";
    public const string Sector = "sector";
    public const string LostReason = "lost-reason";

    /// <summary>In the order the public bundle lists them: the nine kinds of the site. <see cref="LostReason"/> (part 22) is internal and never in the bundle.</summary>
    public static readonly IReadOnlyList<string> Public =
    [
        DoorType, DoorFamily, DoorColor, Accessory, CustomerType, StockCategory, DefectCategory, CheckItem, Sector,
    ];

    /// <summary>Every kind the lookups table holds: the public ones, then the internal ones.</summary>
    public static readonly IReadOnlyList<string> All = [.. Public, LostReason];

    /// <summary>The kinds the door model is built from: the last active one of each can never be switched off (R7).</summary>
    public static readonly IReadOnlySet<string> NeedsOneActive =
        new HashSet<string>([DoorType, DoorFamily, DoorColor], StringComparer.Ordinal).ToFrozenSet(StringComparer.Ordinal);

    public static bool IsKnown(string? kind) => kind is not null && All.Contains(kind);
}
