namespace Rawaq.Domain.Identity;

/// <summary>Account state (kebab-case text in JSON and the database).</summary>
public enum UserStatus
{
    Active = 0,
    Invited = 1,
    Suspended = 2,
    Locked = 3,
}
