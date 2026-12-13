using Rawaq.Domain.Crm;

namespace Rawaq.Application.Common.Search;

/// <summary>
/// Builds the <c>LIKE</c> patterns of the free-text search (spec 04 R9). The wildcard characters of the user's text are escaped so a search for
/// <c>50%</c> finds "50%" and nothing else. The patterns are used against the trigram indexed columns (<c>name_search</c>, <c>phone_digits</c>).
/// </summary>
public static class SearchPattern
{
    /// <summary>Texts shorter than this are ignored (R9).</summary>
    public const int MinLength = 2;

    /// <summary>The escape character of the LIKE patterns (passed explicitly: the default of the provider is none).</summary>
    public const string EscapeCharacter = "\\";

    /// <summary>The digits of a query count as a phone search from this many (R9).</summary>
    public const int MinPhoneDigits = 3;

    public static bool IsUsable(string? q) => q is not null && q.Trim().Length >= MinLength;

    /// <summary><c>%text%</c> with <c>\</c>, <c>%</c> and <c>_</c> escaped.</summary>
    public static string Contains(string text) => "%" + Escape(text) + "%";

    /// <summary><c>text%</c> with <c>\</c>, <c>%</c> and <c>_</c> escaped (spec 14: the prefix rank).</summary>
    public static string StartsWith(string text) => Escape(text) + "%";

    /// <summary>The text with the LIKE wildcards and the escape character escaped.</summary>
    public static string Escape(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>The <c>%digits%</c> pattern when the query has enough digits to be a phone search; otherwise null.</summary>
    public static string? PhoneContains(string q)
    {
        var digits = PhoneKey.Digits(q);
        return digits.Length >= MinPhoneDigits ? "%" + digits + "%" : null;
    }
}
