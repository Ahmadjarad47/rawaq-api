namespace Rawaq.Domain.Messaging;

/// <summary>
/// R10: the number a message goes to, digits only. A leading <c>00</c> is dropped, an 8-digit (Kuwaiti) number gets <c>965</c> in front,
/// and anything shorter than 8 or longer than 15 digits is no number at all (null).
/// </summary>
public static class PhoneNormalizer
{
    public static string? ToDigits(string? phone)
    {
        var digits = Rawaq.Domain.Crm.PhoneKey.Digits(phone);
        if (digits.StartsWith("00", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }

        if (digits.Length == 8)
        {
            digits = "965" + digits;
        }

        return digits.Length is >= 8 and <= 15 ? digits : null;
    }
}
