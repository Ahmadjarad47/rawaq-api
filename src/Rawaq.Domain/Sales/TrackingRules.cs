using System.Text.RegularExpressions;

namespace Rawaq.Domain.Sales;

/// <summary>Part 27: the small rules of the tracking page and the public lookup (the first name, the order number a customer types, the phone length).</summary>
public static partial class TrackingRules
{
    public const int FirstNameMaxLength = 40;
    public const int MinPhoneDigits = 8;

    /// <summary>Part 27 R4: the first word of the customer name (up to 40 characters).</summary>
    public static string FirstName(string? name)
    {
        var first = (name ?? string.Empty).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        return first.Length > FirstNameMaxLength ? first[..FirstNameMaxLength] : first;
    }

    /// <summary>Part 27 R10: the order number as typed, cleaned: spaces out, upper case, <c>ORD-</c> added when missing. Null when it is not <c>ORD-YYYY-NNNNN</c> (five digits or more).</summary>
    public static string? NormalizeOrderNo(string? typed)
    {
        var no = string.Concat((typed ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        if (!no.StartsWith("ORD-", StringComparison.Ordinal))
        {
            no = "ORD-" + no;
        }

        return OrderNoShape().IsMatch(no) ? no : null;
    }

    /// <summary>Part 27 addendum: a quote number as typed (<c>Q-0002</c>, <c>q 0002</c>, <c>Q0002</c>), cleaned to <c>Q-NNNN</c> (four digits or more). Null when it is not one.</summary>
    public static string? NormalizeQuoteNo(string? typed)
    {
        var no = string.Concat((typed ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        var match = QuoteNoShape().Match(no);
        return match.Success ? "Q-" + match.Groups[1].Value : null;
    }

    /// <summary>Part 27 R10: a phone the lookup can match has at least eight digits.</summary>
    public static bool IsLookupPhone(string? phone) => (phone ?? string.Empty).Count(char.IsAsciiDigit) >= MinPhoneDigits;

    [GeneratedRegex(@"^ORD-\d{4}-\d{5,}$")]
    private static partial Regex OrderNoShape();

    [GeneratedRegex(@"^Q-?(\d{4,})$")]
    private static partial Regex QuoteNoShape();
}
