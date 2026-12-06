using System.Text.RegularExpressions;

namespace Rawaq.Domain.Identity;

/// <summary>R3: the e-mail shape the front end accepts (<c>EMAIL_RE</c>). Stored trimmed and lower-case.</summary>
public static partial class EmailRules
{
    public const int MaxLength = 254;

    public static bool IsValid(string? email) => email is not null && email.Length <= MaxLength && Shape().IsMatch(email.Trim());

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$")]
    private static partial Regex Shape();
}
