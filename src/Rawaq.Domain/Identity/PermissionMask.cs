namespace Rawaq.Domain.Identity;

/// <summary>Helpers over the <see cref="UInt128"/> bitmask of a user's effective permissions (one bit per key).</summary>
public static class PermissionMask
{
    /// <summary>Every one of the 102 bits set (what the system role always holds).</summary>
    public static readonly UInt128 Full = (UInt128.One << Permissions.All.Count) - UInt128.One;

    public static UInt128 Of(string key) => UInt128.One << Permissions.BitOf(key);

    /// <summary>The mask of the given keys; unknown keys are ignored.</summary>
    public static UInt128 From(IEnumerable<string> keys)
    {
        var mask = UInt128.Zero;
        foreach (var key in keys)
        {
            if (Permissions.TryBitOf(key, out var bit))
            {
                mask |= UInt128.One << bit;
            }
        }

        return mask;
    }

    public static bool Has(UInt128 mask, string key) =>
        Permissions.TryBitOf(key, out var bit) && (mask & (UInt128.One << bit)) != UInt128.Zero;

    /// <summary>The keys set in the mask, in bit order.</summary>
    public static IReadOnlyList<string> Keys(UInt128 mask) =>
        [.. Permissions.All.Where((_, bit) => (mask & (UInt128.One << bit)) != UInt128.Zero)];

    /// <summary>The bits <paramref name="requested"/> has that <paramref name="held"/> lacks (R11: nobody grants beyond their own).</summary>
    public static UInt128 Beyond(UInt128 requested, UInt128 held) => requested & ~held;
}
