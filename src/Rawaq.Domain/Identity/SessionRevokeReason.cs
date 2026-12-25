namespace Rawaq.Domain.Identity;

/// <summary>Why a session ended (kebab-case text: <c>password-change</c>, <c>reuse-detected</c>...).</summary>
public enum SessionRevokeReason
{
    Logout = 0,
    Admin = 1,
    PasswordChange = 2,
    PasswordReset = 3,
    UserSuspended = 4,
    UserDeleted = 5,
    ReuseDetected = 6,
    MfaChange = 7,
}
