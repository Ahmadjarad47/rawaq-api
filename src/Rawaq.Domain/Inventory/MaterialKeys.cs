using System.Collections.Frozen;

namespace Rawaq.Domain.Inventory;

/// <summary>The eleven material keys of the ETA engine (spec 07 section 2): a stock item may stand for one of them, and each key belongs to one item at most.</summary>
public static class MaterialKeys
{
    public static readonly IReadOnlyList<string> All =
    [
        "profile_white", "profile_grey", "board_wpc", "film_walnut", "film_oak", "film_black", "hinges", "lock", "handle", "glass", "edge",
    ];

    private static readonly FrozenSet<string> Known = All.ToFrozenSet(StringComparer.Ordinal);

    public static bool IsKnown(string? key) => key is not null && Known.Contains(key);
}
