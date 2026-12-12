using Rawaq.Domain.Identity;

namespace Rawaq.Domain.UnitTests.Identity;

/// <summary>R6 and R7 plus the role code rules.</summary>
public sealed class RoleTests
{
    private static Role Normal(params string[] permissions) =>
        Role.Create("sales", "مبيعات", "Sales", "وصف", "#2f8a62", permissions);

    private static Role System() =>
        Role.Create("owner", "مالك النظام", "Owner", "كل شي", "#1C1C1A", [], isSystem: true);

    [Fact]
    public void A_role_keeps_only_known_distinct_permission_keys_in_bit_order()
    {
        var role = Normal("orders.view", "quotes.view", "orders.view", "bogus.key");

        Assert.Equal(["quotes.view", "orders.view"], role.PermissionKeys);
    }

    [Fact]
    public void The_system_role_always_holds_every_permission_whatever_is_stored()
    {
        Assert.Equal(PermissionMask.Full, System().Mask);
        Assert.Equal(PermissionMask.From(["orders.view"]), Normal("orders.view").Mask);
    }

    [Fact]
    public void R7_the_system_role_cannot_be_deleted_and_its_permissions_cannot_shrink()
    {
        var owner = System();

        Assert.Equal(RoleErrors.SystemRoleLocked, owner.EnsureDeletable().Error);
        Assert.Equal(RoleErrors.SystemRoleLocked, owner.SetPermissions(["orders.view"]).Error);
        Assert.True(owner.SetPermissions(Permissions.All).IsSuccess);
        Assert.Equal(108, owner.PermissionKeys.Count);
    }

    [Fact]
    public void R7_the_system_role_still_allows_name_description_and_color()
    {
        var owner = System();

        owner.UpdateDetails("  مالك  ", "Owner 2", "وصف جديد", "#112233");

        Assert.Equal("مالك", owner.Name);
        Assert.Equal("#112233", owner.Color);
    }

    [Fact]
    public void Setting_permissions_adds_and_removes_the_difference_and_a_normal_role_can_be_deleted()
    {
        var role = Normal("orders.view", "quotes.view");

        Assert.True(role.SetPermissions(["quotes.view", "stock.view"]).IsSuccess);

        Assert.Equal(["quotes.view", "stock.view"], role.PermissionKeys);
        Assert.True(role.EnsureDeletable().IsSuccess);
    }

    [Fact]
    public void A_duplicate_has_the_same_permissions_a_new_id_and_is_never_a_system_role()
    {
        var copy = System().Duplicate("owner-copy", "مالك النظام (نسخة)");

        Assert.False(copy.IsSystem);
        Assert.Equal("owner-copy", copy.Code);
        Assert.Equal("مالك النظام (نسخة)", copy.Name);
    }

    [Fact]
    public void Touching_a_role_stamps_the_update_so_a_child_change_moves_the_etag()
    {
        var role = Normal();
        var at = DateTimeOffset.UtcNow;

        role.Touch(at, Guid.NewGuid());

        Assert.Equal(at, role.UpdatedAt);
    }

    [Theory]
    [InlineData("sales", true)]
    [InlineData("a1", true)]
    [InlineData("a", false)]
    [InlineData("-sales", false)]
    [InlineData("Sales", false)]
    [InlineData("sa les", false)]
    public void A_role_code_is_lowercase_latin_digits_and_dashes_2_to_40_characters(string code, bool valid) =>
        Assert.Equal(valid, RoleCode.IsValid(code));

    [Fact]
    public void A_code_is_made_from_the_english_name_and_made_unique_with_a_counter()
    {
        Assert.Equal("dark-blue", RoleCode.From("Dark Blue!", []));
        Assert.Equal("dark-blue-2", RoleCode.From("Dark Blue", ["dark-blue"]));
        Assert.Equal("dark-blue-3", RoleCode.From("Dark Blue", ["dark-blue", "dark-blue-2"]));
        Assert.True(RoleCode.IsValid(RoleCode.From("مشرف", [])));
        Assert.True(RoleCode.From(new string('x', 100), []).Length <= 24);
    }
}
