using Rawaq.Domain.Identity;

namespace Rawaq.Domain.UnitTests.Identity;

/// <summary>The 108 permission keys and their UInt128 bitmask (spec 01 section 3).</summary>
public sealed class PermissionsTests
{
    [Fact]
    public void There_are_18_modules_times_6_actions_that_is_108_unique_keys_in_front_end_order()
    {
        Assert.Equal(18, Permissions.Modules.Count);
        Assert.Equal(6, Permissions.Actions.Count);
        Assert.Equal(108, Permissions.All.Count);
        Assert.Equal(108, Permissions.All.Distinct().Count());
        Assert.Equal("dashboard.view", Permissions.All[0]);
        Assert.Equal("aftersales.export", Permissions.All[^1]);
        Assert.Equal("setup.export", Permissions.All[101]);
    }

    [Fact]
    public void A_key_bit_is_module_index_times_six_plus_action_index()
    {
        Assert.Equal(0, Permissions.BitOf("dashboard.view"));
        Assert.Equal(5, Permissions.BitOf("dashboard.export"));
        Assert.Equal(6, Permissions.BitOf("quotes.view"));
        Assert.Equal(15 * 6 + 4, Permissions.BitOf("users.approve"));
        Assert.Equal(101, Permissions.BitOf("setup.export"));
        Assert.Equal(102, Permissions.BitOf("aftersales.view"));
        Assert.Equal(107, Permissions.BitOf("aftersales.export"));
    }

    [Fact]
    public void The_full_mask_has_exactly_108_bits_and_round_trips_through_the_keys()
    {
        Assert.Equal(108, (int)UInt128.PopCount(PermissionMask.Full));
        Assert.Equal(Permissions.All, PermissionMask.Keys(PermissionMask.Full));
        Assert.Equal(PermissionMask.Full, PermissionMask.From(Permissions.All));
    }

    [Fact]
    public void A_mask_answers_has_in_constant_time_and_ignores_unknown_keys()
    {
        var mask = PermissionMask.From(["orders.view", "orders.edit", "not.a.key"]);

        Assert.True(PermissionMask.Has(mask, "orders.view"));
        Assert.True(PermissionMask.Has(mask, "orders.edit"));
        Assert.False(PermissionMask.Has(mask, "orders.delete"));
        Assert.False(PermissionMask.Has(mask, "nonsense"));
        Assert.Equal(2, (int)UInt128.PopCount(mask));
    }

    [Fact]
    public void Beyond_is_what_is_requested_and_not_held()
    {
        var held = PermissionMask.From(["quotes.view", "orders.view"]);
        var requested = PermissionMask.From(["quotes.view", "users.delete"]);

        Assert.Equal(["users.delete"], PermissionMask.Keys(PermissionMask.Beyond(requested, held)));
        Assert.Equal(UInt128.Zero, PermissionMask.Beyond(held, PermissionMask.Full));
    }

    [Theory]
    [InlineData("users.view", true)]
    [InlineData("users.fly", false)]
    [InlineData("view", false)]
    [InlineData(null, false)]
    public void IsKnown_accepts_only_module_dot_action(string? key, bool known) => Assert.Equal(known, Permissions.IsKnown(key));
}
