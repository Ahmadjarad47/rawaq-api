using System.Text.RegularExpressions;

namespace Rawaq.Domain.Sales;

/// <summary>Part 27: the small rules of the tracking page and the public lookup (the first name, the order number a customer types, the phone length).</summary>
public static partial class TrackingRules
{
    public const int FirstNameMaxLength = 40;
    public const int MinPhoneDigits = 8;

    /// <summary>First words that name a kind of customer, not a customer: "Hello company" says nothing and the full name must stay out of the public page (R3), so no name is shown.</summary>
    private static readonly HashSet<string> EntityWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "شركة", "الشركة", "مؤسسة", "مجموعة", "مكتب", "معرض", "مصنع", "محل", "محلات", "مجمع", "برج", "عمارة", "فندق", "مدرسة", "مستشفى", "مطعم", "جمعية", "فيلا", "بيت", "ديوان",
        "Company", "The", "Villa", "Hotel", "Tower", "Office",
    };

    /// <summary>First words that only mean something with the next one: عبد الله, أبو سلطان, م. هدى.</summary>
    private static readonly HashSet<string> OpeningWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "عبد", "أبو", "ابو", "بو", "أم", "ام", "بنت", "ابن", "بن", "آل", "م.", "د.", "أ.", "م", "د", "أ", "السيد", "السيدة", "المهندس", "المهندسة", "الدكتور", "الدكتورة", "الشيخ", "الشيخة",
        "Abu", "Umm", "Abd", "Abdul", "Mr", "Mr.", "Mrs", "Mrs.", "Ms", "Ms.", "Dr", "Dr.", "Eng", "Eng.",
    };

    /// <summary>
    /// Part 27 R4: how the public pages call the customer (up to 40 characters): the first word of the name, with the next word when the first is only an opening (أبو سلطان). Empty for a company or a place
    /// (شركة الخليج): the page then greets without a name.
    /// </summary>
    public static string FirstName(string? name)
    {
        var words = (name ?? string.Empty).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var take = words.Length == 0 || EntityWords.Contains(words[0]) ? 0 : OpeningWords.Contains(words[0]) ? 2 : 1;
        var shown = string.Join(' ', words.Take(take));
        return shown.Length > FirstNameMaxLength ? shown[..FirstNameMaxLength].TrimEnd() : shown;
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
