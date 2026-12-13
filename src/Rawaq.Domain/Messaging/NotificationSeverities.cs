namespace Rawaq.Domain.Messaging;

/// <summary>The stored severity texts of a notification (<c>info</c>, <c>warn</c>, <c>bad</c>).</summary>
public static class NotificationSeverities
{
    public const string Info = "info";
    public const string Warn = "warn";
    public const string Bad = "bad";

    public static readonly IReadOnlyList<string> All = [Info, Warn, Bad];
}
