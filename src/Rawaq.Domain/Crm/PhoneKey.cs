namespace Rawaq.Domain.Crm;

/// <summary>
/// R7: phone matching. The digits of a phone give a set of candidates so <c>+965 9912 3456</c>, <c>99123456</c> and <c>0096599123456</c>
/// meet: the digits themselves; without a leading <c>00</c>; <c>965</c> in front of a Kuwaiti 8-digit number; and the 8 digits behind a
/// <c>965</c>-prefixed 11-digit number. The match is <c>phone_digits = ANY(candidates)</c>.
/// </summary>
public static class PhoneKey
{
    private const string CountryCode = "965";

    /// <summary>Only the ASCII digits (the same as the generated <c>phone_digits</c> columns).</summary>
    public static string Digits(string? phone) =>
        string.IsNullOrEmpty(phone) ? string.Empty : string.Concat(phone.Where(char.IsAsciiDigit));

    public static IReadOnlyList<string> Candidates(string? phoneOrDigits)
    {
        var digits = Digits(phoneOrDigits);
        if (digits.Length == 0)
        {
            return [];
        }

        var set = new List<string> { digits };
        var local = digits.StartsWith("00", StringComparison.Ordinal) ? digits[2..] : digits;
        Add(set, local);
        if (local.Length == 8)
        {
            Add(set, CountryCode + local);
        }

        if (local.Length == 11 && local.StartsWith(CountryCode, StringComparison.Ordinal))
        {
            Add(set, local[3..]);
        }

        return set;
    }

    private static void Add(List<string> set, string value)
    {
        if (value.Length > 0 && !set.Contains(value, StringComparer.Ordinal))
        {
            set.Add(value);
        }
    }
}
