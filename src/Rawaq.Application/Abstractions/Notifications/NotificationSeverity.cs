namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>How loud a notification is: information, a warning, or something wrong. The JSON and the database use <c>info</c>, <c>warn</c>, <c>bad</c>.</summary>
public enum NotificationSeverity
{
    /// <summary>Good to know.</summary>
    Info = 0,

    /// <summary>Needs a look soon.</summary>
    Warn = 1,

    /// <summary>Needs action now.</summary>
    Bad = 2,
}
