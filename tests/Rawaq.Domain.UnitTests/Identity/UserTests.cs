using Rawaq.Domain.Identity;

namespace Rawaq.Domain.UnitTests.Identity;

/// <summary>R2, R4, R5, R12, R15, R17, R18, R22 and the effective permissions of a user.</summary>
public sealed class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private static Role Sales() => Role.Create("sales", "مبيعات", "Sales", string.Empty, "#2f8a62", ["quotes.view", "orders.view", "orders.edit"]);

    private static Role Owner() => Role.Create("owner", "مالك", "Owner", string.Empty, "#1C1C1A", [], isSystem: true);

    private static User Create(Role? role = null, bool invite = false) =>
        User.Create(" Noura@Rawaq.Example ", "نورة", "Noura", "+965 9900 1003", "#2f8a62", role ?? Sales(), "المبيعات", "مسؤولة", null, invite, "hash", Now);

    [Fact]
    public void A_new_user_has_a_normalized_email_must_change_the_password_and_is_active_or_invited()
    {
        var active = Create();
        var invited = Create(invite: true);

        Assert.Equal("noura@rawaq.example", active.Email);
        Assert.True(active.MustChangePassword);
        Assert.Equal(UserStatus.Active, active.Status);
        Assert.Equal(UserStatus.Invited, invited.Status);
        Assert.NotEmpty(active.SecurityStamp);
    }

    [Fact]
    public void R2_the_fifth_wrong_password_locks_the_account_for_15_minutes_without_changing_the_status()
    {
        var user = Create();

        for (var i = 1; i <= 4; i++)
        {
            Assert.False(user.RegisterFailedLogin(Now));
            Assert.Equal(i, user.FailedLogins);
            Assert.False(user.IsTimeLocked(Now));
        }

        Assert.True(user.RegisterFailedLogin(Now));
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Null(user.StatusReason);
        Assert.Equal(0, user.FailedLogins);
        Assert.Equal(Now.AddMinutes(15), user.LockedUntil);
        Assert.True(user.IsTimeLocked(Now.AddMinutes(14)));
        Assert.False(user.IsTimeLocked(Now.AddMinutes(15)));
    }

    [Fact]
    public void A_timed_lock_expires_and_then_needs_five_new_failures()
    {
        var user = Create();
        Lock(user, Now);
        var later = Now.AddMinutes(16);

        Assert.False(user.IsTimeLocked(later));
        for (var i = 0; i < 4; i++)
        {
            Assert.False(user.RegisterFailedLogin(later));
        }

        Assert.False(user.IsTimeLocked(later));
        Assert.True(user.RegisterFailedLogin(later));
    }

    [Fact]
    public void Every_further_lock_doubles_the_duration_up_to_24_hours_and_a_success_resets_it()
    {
        var user = Create();
        var expected = new[] { 15, 30, 60, 120, 240, 480, 960, 1440, 1440 };
        var at = Now;
        foreach (var minutes in expected)
        {
            Lock(user, at);
            Assert.Equal(at.AddMinutes(minutes), user.LockedUntil);
            at = user.LockedUntil!.Value.AddSeconds(1);
        }

        user.RegisterSuccessfulLogin(at);
        Assert.Null(user.LockedUntil);
        Assert.Equal(0, user.LockCount);
        Lock(user, at);
        Assert.Equal(at.AddMinutes(15), user.LockedUntil);
    }

    [Fact]
    public void A_timed_lock_can_be_unlocked_by_an_admin_and_is_cleared_by_a_reset()
    {
        var user = Create();
        Lock(user, Now);

        Assert.True(user.Unlock(Now).IsSuccess);
        Assert.False(user.IsTimeLocked(Now));
        Assert.Equal(UserErrors.NotLocked, user.Unlock(Now).Error);

        Lock(user, Now);
        user.ResetPassword("new-hash", Now);
        Assert.False(user.IsTimeLocked(Now));
        Assert.Equal(0, user.LockCount);
    }

    private static void Lock(User user, DateTimeOffset at)
    {
        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            user.RegisterFailedLogin(at);
        }
    }

    [Fact]
    public void R4_a_suspended_or_locked_account_cannot_sign_in_and_an_active_or_invited_one_can()
    {
        var suspended = Create();
        suspended.Suspend("سبب");
        var locked = Create();
        locked.SeedLocked();

        Assert.Equal(AuthErrors.AccountSuspended, suspended.EnsureCanSignIn().Error);
        Assert.Equal(AuthErrors.AccountLocked, locked.EnsureCanSignIn().Error);
        Assert.True(Create().EnsureCanSignIn().IsSuccess);
        Assert.True(Create(invite: true).EnsureCanSignIn().IsSuccess);
    }

    [Fact]
    public void R5_a_successful_login_clears_failures_stamps_the_time_and_activates_an_invited_user()
    {
        var user = Create(invite: true);
        user.RegisterFailedLogin(Now);

        user.RegisterSuccessfulLogin(Now);

        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(0, user.FailedLogins);
        Assert.Equal(Now, user.LastLoginAt);
    }

    [Fact]
    public void R17_only_a_locked_account_is_unlocked()
    {
        var user = Create();
        Assert.Equal(UserErrors.NotLocked, user.Unlock(Now).Error);
        user.SeedLocked();

        Assert.True(user.Unlock(Now).IsSuccess);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(0, user.FailedLogins);
        Assert.Null(user.StatusReason);
    }

    [Theory]
    [InlineData(UserStatus.Suspended)]
    [InlineData(UserStatus.Locked)]
    [InlineData(UserStatus.Invited)]
    public void R18_activating_suspended_locked_or_invited_makes_it_active_and_clears_failures_and_reason(UserStatus from)
    {
        var user = Create(invite: from == UserStatus.Invited);
        if (from == UserStatus.Suspended)
        {
            user.Suspend("سبب");
        }
        else if (from == UserStatus.Locked)
        {
            user.SeedLocked();
        }

        Assert.True(user.Activate().IsSuccess);

        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(0, user.FailedLogins);
        Assert.Null(user.StatusReason);
        Assert.Equal(UserErrors.AlreadyActive, user.Activate().Error);
    }

    [Fact]
    public void R15_an_admin_reset_forces_a_change_clears_failures_unlocks_and_rotates_the_stamp()
    {
        var user = Create();
        user.SetMustChangePassword(false);
        user.SeedLocked();
        user.RegisterFailedLogin(Now);

        var stamp = user.SecurityStamp;

        user.ResetPassword("new-hash", Now);

        Assert.True(user.MustChangePassword);
        Assert.Equal(0, user.FailedLogins);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal("new-hash", user.PasswordHash);
        Assert.NotEqual(stamp, user.SecurityStamp);
    }

    [Fact]
    public void Changing_the_password_clears_the_forced_change_and_rotates_the_stamp()
    {
        var user = Create();
        var stamp = user.SecurityStamp;

        user.SetPassword("mine", Now);

        Assert.False(user.MustChangePassword);
        Assert.NotEqual(stamp, user.SecurityStamp);
    }

    [Fact]
    public void Archiving_marks_the_user_deleted()
    {
        var user = Create();

        user.Archive(Now);

        Assert.True(user.IsArchived);
        Assert.Equal(Now, user.DeletedAt);
    }

    [Fact]
    public void Effective_permissions_are_the_role_plus_allow_minus_deny()
    {
        var user = Create();
        Assert.True(user.SetOverride("orders.delete", OverrideState.Allow).IsSuccess);
        Assert.True(user.SetOverride("quotes.view", OverrideState.Deny).IsSuccess);

        Assert.Equal(["orders.view", "orders.edit", "orders.delete"], PermissionMask.Keys(user.Mask));
    }

    [Fact]
    public void R22_an_exception_that_equals_the_role_is_not_stored_and_inherit_clears_it()
    {
        var user = Create();

        user.SetOverride("orders.view", OverrideState.Allow);
        user.SetOverride("stock.view", OverrideState.Deny);
        Assert.Empty(user.Overrides);

        user.SetOverride("orders.delete", OverrideState.Allow);
        Assert.Single(user.Overrides);
        user.SetOverride("orders.delete", OverrideState.Inherit);
        Assert.Empty(user.Overrides);
    }

    [Fact]
    public void An_exception_can_flip_from_allow_to_deny_and_still_be_one_row()
    {
        var user = Create();
        user.SetOverride("orders.view", OverrideState.Deny);
        user.SetOverride("orders.view", OverrideState.Deny);

        Assert.Equal(new Dictionary<string, bool> { ["orders.view"] = false }, user.OverrideMap);
    }

    [Fact]
    public void R12_the_system_role_user_has_every_permission_and_takes_no_exceptions()
    {
        var owner = Create(Owner());

        Assert.Equal(PermissionMask.Full, owner.Mask);
        Assert.Equal(UserErrors.OwnerOverridesNotAllowed, owner.SetOverride("orders.view", OverrideState.Deny).Error);
    }

    [Fact]
    public void R12_moving_a_user_with_exceptions_into_the_system_role_drops_them()
    {
        var user = Create();
        user.SetOverride("orders.delete", OverrideState.Allow);

        user.ChangeRole(Owner());

        Assert.Empty(user.Overrides);
        Assert.True(user.Role.IsSystem);
    }

    [Fact]
    public void R9_an_active_owner_is_recognised_and_a_suspended_or_archived_one_is_not()
    {
        var owner = Create(Owner());
        Assert.True(owner.IsActiveOwner);

        owner.Suspend("x");
        Assert.False(owner.IsActiveOwner);

        var archived = Create(Owner());
        archived.Archive(Now);
        Assert.False(archived.IsActiveOwner);
        Assert.False(Create().IsActiveOwner);
    }
}
