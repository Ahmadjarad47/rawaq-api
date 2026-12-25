using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>
/// A person who can sign in (<c>identity.users</c>). Deleting is archiving (<see cref="DeletedAt"/>); the e-mail is stored
/// trimmed and lower-case. Effective permissions are the role's, plus <c>allow</c> exceptions, minus <c>deny</c> exceptions
/// (the system role always holds all of them). Exception rows are children: change them through <see cref="SetOverride"/>
/// and then <see cref="Touch"/> so the user's ETag and audit move with them.
/// </summary>
public sealed class User : AuditableEntity
{
    public const int NameMaxLength = 100;
    public const int PhoneMaxLength = 30;
    public const int DepartmentMaxLength = 60;
    public const int JobTitleMaxLength = 80;
    public const int NotesMaxLength = 500;
    public const int StatusReasonMaxLength = 200;

    /// <summary>R2: the fifth wrong password locks the account for a while (a timed lock, never a permanent one).</summary>
    public const short MaxFailedLogins = 5;

    /// <summary>The first timed lock; every further lock doubles it up to <see cref="MaxLockDuration"/>.</summary>
    public static readonly TimeSpan BaseLockDuration = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan MaxLockDuration = TimeSpan.FromHours(24);

    public const string TooManyFailures = "too-many-failures";

    private const string ManagerRoleCode = "manager";

    private readonly List<UserPermissionOverride> _overrides = [];

    private User()
    {
    }

    public string Email { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string AvatarColor { get; private set; } = string.Empty;

    public Guid RoleId { get; private set; }

    public Role Role { get; private set; } = null!;

    public UserStatus Status { get; private set; }

    public string? StatusReason { get; private set; }

    public string Department { get; private set; } = string.Empty;

    public string JobTitle { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    /// <summary>R23: the person linked an authenticator app; every sign-in asks for its code.</summary>
    public bool MfaEnabled { get; private set; }

    /// <summary>R23: an administrator asked this person to link one (some roles have to anyway, see <see cref="MfaMandatory"/>).</summary>
    public bool MfaRequired { get; private set; }

    /// <summary>The TOTP secret, encrypted.</summary>
    public byte[]? MfaSecret { get; private set; }

    /// <summary>A secret shown as a QR code but not proven with a code yet, encrypted.</summary>
    public byte[]? MfaPendingSecret { get; private set; }

    /// <summary>The time step of the last code used: a code works once.</summary>
    public long MfaLastStep { get; private set; }

    /// <summary>SHA-256 of the unused recovery codes.</summary>
    public string[] MfaRecoveryHashes { get; private set; } = [];

    public short FailedLogins { get; private set; }

    /// <summary>How many timed locks in a row (cleared by a successful sign-in); drives the doubling.</summary>
    public short LockCount { get; private set; }

    /// <summary>The automatic lock after too many wrong passwords ends at this time. Separate from <see cref="UserStatus.Locked"/>.</summary>
    public DateTimeOffset? LockedUntil { get; private set; }

    public bool MustChangePassword { get; private set; }

    public string PasswordHash { get; private set; } = string.Empty;

    public DateTimeOffset PasswordChangedAt { get; private set; }

    /// <summary>Rotated on a password change or reset.</summary>
    public string SecurityStamp { get; private set; } = string.Empty;

    public DateTimeOffset? LastLoginAt { get; private set; }

    /// <summary>Set when the account is archived (a delete); archived users never show up and cannot sign in.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyCollection<UserPermissionOverride> Overrides => _overrides;

    public bool IsArchived => DeletedAt is not null;

    /// <summary>R9: an active, not archived user holding the system role.</summary>
    public bool IsActiveOwner => Status == UserStatus.Active && DeletedAt is null && Role.IsSystem;

    /// <summary>The effective permissions as a bitmask (needs <see cref="Role"/> and its permissions loaded).</summary>
    public UInt128 Mask
    {
        get
        {
            if (Role.IsSystem)
            {
                return PermissionMask.Full;
            }

            var allow = PermissionMask.From(_overrides.Where(o => o.Allow).Select(o => o.Permission));
            var deny = PermissionMask.From(_overrides.Where(o => !o.Allow).Select(o => o.Permission));
            return (Role.Mask | allow) & ~deny;
        }
    }

    /// <summary>
    /// R23: owners, managers, anyone who can change user accounts, and whoever an administrator asked. Needs the role, its
    /// permissions and the exceptions loaded.
    /// </summary>
    public bool MfaMandatory =>
        MfaRequired || Role.IsSystem || Role.Code == ManagerRoleCode || PermissionMask.Has(Mask, Permissions.UsersEdit);

    /// <summary>The stored exceptions as <c>permission to allow</c>.</summary>
    public IReadOnlyDictionary<string, bool> OverrideMap => _overrides.ToDictionary(o => o.Permission, o => o.Allow, StringComparer.Ordinal);

    /// <summary>R3 is checked by the handler (uniqueness); the temporary password makes <see cref="MustChangePassword"/> true.</summary>
    public static User Create(
        string email,
        string name,
        string nameEn,
        string phone,
        string avatarColor,
        Role role,
        string department,
        string jobTitle,
        string? notes,
        bool invite,
        string passwordHash,
        DateTimeOffset now)
    {
        var user = new User
        {
            Status = invite ? UserStatus.Invited : UserStatus.Active,
            MustChangePassword = true,
            PasswordHash = passwordHash,
            PasswordChangedAt = now,
            SecurityStamp = NewStamp(),
        };
        user.UpdateProfile(email, name, nameEn, phone, avatarColor, department, jobTitle, notes);
        user.AssignRole(role);
        return user;
    }

    public void UpdateProfile(
        string email, string name, string nameEn, string phone, string avatarColor, string department, string jobTitle, string? notes)
    {
        Email = EmailRules.Normalize(email);
        Name = name.Trim();
        NameEn = nameEn.Trim();
        Phone = phone.Trim();
        AvatarColor = avatarColor.Trim();
        Department = department.Trim();
        JobTitle = jobTitle.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>
    /// Gives the user another role. Exceptions do not apply to the system role (R12), so moving a user into it drops them.
    /// Guards (R9 last owner, R10 self, R11 beyond own permissions) are the handler's job.
    /// </summary>
    public void ChangeRole(Role role)
    {
        if (role.Id == RoleId)
        {
            return;
        }

        AssignRole(role);
    }

    /// <summary>R19: suspends the account with a reason; the handler revokes the sessions.</summary>
    public void Suspend(string reason)
    {
        Status = UserStatus.Suspended;
        StatusReason = reason.Trim();
    }

    /// <summary>R18: suspended, locked or invited becomes active; an already active account is refused.</summary>
    public Result Activate()
    {
        if (Status == UserStatus.Active)
        {
            return UserErrors.AlreadyActive;
        }

        Status = UserStatus.Active;
        StatusReason = null;
        ClearLock();
        return Result.Success();
    }

    /// <summary>R17: only a locked account (an admin lock, or a timed lock still running) is unlocked.</summary>
    public Result Unlock(DateTimeOffset now)
    {
        if (Status != UserStatus.Locked && !IsTimeLocked(now))
        {
            return UserErrors.NotLocked;
        }

        if (Status == UserStatus.Locked)
        {
            Status = UserStatus.Active;
            StatusReason = null;
        }

        ClearLock();
        return Result.Success();
    }

    /// <summary>True while an automatic lock is running.</summary>
    public bool IsTimeLocked(DateTimeOffset now) => LockedUntil is { } until && until > now;

    /// <summary>R4: a suspended or locked account does not sign in. Checked before the password.</summary>
    public Result EnsureCanSignIn() => Status switch
    {
        UserStatus.Suspended => AuthErrors.AccountSuspended,
        UserStatus.Locked => AuthErrors.AccountLocked,
        _ => Result.Success(),
    };

    /// <summary>
    /// R2: counts a wrong password; the fifth one locks the account for 15 minutes (doubling on every further lock, up to 24 hours)
    /// and starts the count again. The status is not changed. Returns true when this call locked it.
    /// </summary>
    public bool RegisterFailedLogin(DateTimeOffset now)
    {
        FailedLogins++;
        if (FailedLogins < MaxFailedLogins)
        {
            return false;
        }

        LockCount = (short)Math.Min(LockCount + 1, 16);
        var minutes = Math.Min(BaseLockDuration.TotalMinutes * Math.Pow(2, LockCount - 1), MaxLockDuration.TotalMinutes);
        LockedUntil = now + TimeSpan.FromMinutes(minutes);
        FailedLogins = 0;
        return true;
    }

    /// <summary>Seeding only: an administrator-style lock (status locked) for the demo data.</summary>
    public void SeedLocked()
    {
        Status = UserStatus.Locked;
        StatusReason = TooManyFailures;
    }

    /// <summary>R5: success clears the failures, stamps the login time and turns the first login of an invited user into active.</summary>
    public void RegisterSuccessfulLogin(DateTimeOffset now)
    {
        if (Status == UserStatus.Invited)
        {
            Status = UserStatus.Active;
            StatusReason = null;
        }

        ClearLock();
        LastLoginAt = now;
    }

    /// <summary>The user chose a new password (R14): the forced-change flag is cleared and the security stamp rotates.</summary>
    public void SetPassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        PasswordChangedAt = now;
        MustChangePassword = false;
        SecurityStamp = NewStamp();
    }

    /// <summary>R15: an administrator reset: temporary password, must change it, failures cleared, a locked account is active again.</summary>
    public void ResetPassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        PasswordChangedAt = now;
        MustChangePassword = true;
        ClearLock();
        SecurityStamp = NewStamp();
        if (Status == UserStatus.Locked)
        {
            Status = UserStatus.Active;
            StatusReason = null;
        }
    }

    public void SetMustChangePassword(bool value) => MustChangePassword = value;

    /// <summary>R23: an administrator asks for two-step sign-in.</summary>
    public void RequireMfa() => MfaRequired = true;

    /// <summary>R23: an administrator's reset (a lost phone): the link is removed; a mandatory account links again at its next request.</summary>
    public void ResetMfa()
    {
        MfaRequired = false;
        ClearMfa();
    }

    /// <summary>The first half of linking: nothing changes for the sign-in until <see cref="EnableMfa"/>.</summary>
    public void StartMfaSetup(byte[] protectedSecret) => MfaPendingSecret = protectedSecret;

    /// <summary>The pending secret was proven with a code: it becomes the one in use (also when moving to a new phone).</summary>
    public void EnableMfa(long usedStep, IEnumerable<string> recoveryHashes)
    {
        MfaSecret = MfaPendingSecret ?? throw new InvalidOperationException("No two-step setup was started.");
        MfaPendingSecret = null;
        MfaEnabled = true;
        MfaLastStep = usedStep;
        MfaRecoveryHashes = [.. recoveryHashes];
    }

    public void DisableMfa() => ClearMfa();

    public void UseMfaStep(long step) => MfaLastStep = step;

    /// <summary>Spends a recovery code; false when it is not one of the unused ones.</summary>
    public bool UseRecoveryCode(string hash)
    {
        if (!MfaRecoveryHashes.Contains(hash))
        {
            return false;
        }

        MfaRecoveryHashes = [.. MfaRecoveryHashes.Where(h => h != hash)];
        return true;
    }

    public void ReplaceRecoveryCodes(IEnumerable<string> hashes) => MfaRecoveryHashes = [.. hashes];

    /// <summary>Archive instead of delete: hidden from lists, cannot sign in, the e-mail becomes free again.</summary>
    public void Archive(DateTimeOffset now) => DeletedAt = now;

    /// <summary>
    /// R12 and R22: no exceptions on a system-role user; an exception is stored only when it differs from the role
    /// (<c>inherit</c>, or an <c>allow</c>/<c>deny</c> the role already gives, clears the row).
    /// </summary>
    public Result SetOverride(string permission, OverrideState state)
    {
        if (Role.IsSystem)
        {
            return UserErrors.OwnerOverridesNotAllowed;
        }

        var existing = _overrides.Find(o => o.Permission == permission);
        var roleHas = PermissionMask.Has(Role.Mask, permission);
        var differs = state switch
        {
            OverrideState.Allow => !roleHas,
            OverrideState.Deny => roleHas,
            _ => false,
        };

        if (!differs)
        {
            if (existing is not null)
            {
                _overrides.Remove(existing);
            }

            return Result.Success();
        }

        var allow = state == OverrideState.Allow;
        if (existing is null)
        {
            _overrides.Add(new UserPermissionOverride(Id, permission, allow));
        }
        else
        {
            existing.Set(allow);
        }

        return Result.Success();
    }

    /// <summary>Seeding only: stores an exception exactly as given (the demo data keeps a harmless no-op deny).</summary>
    public void SeedOverride(string permission, bool allow) => _overrides.Add(new UserPermissionOverride(Id, permission, allow));

    /// <summary>Marks the user as changed even though only its child rows moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private void AssignRole(Role role)
    {
        Role = role;
        RoleId = role.Id;
        if (role.IsSystem)
        {
            _overrides.Clear();
        }
    }

    private void ClearMfa()
    {
        MfaEnabled = false;
        MfaSecret = null;
        MfaPendingSecret = null;
        MfaRecoveryHashes = [];
    }

    private void ClearLock()
    {
        FailedLogins = 0;
        LockCount = 0;
        LockedUntil = null;
    }

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
