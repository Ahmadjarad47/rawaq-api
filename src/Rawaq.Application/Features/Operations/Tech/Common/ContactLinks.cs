namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>The links the phone opens (spec 17 section 5): a map search on the address and a WhatsApp chat with the customer.</summary>
public static class ContactLinks
{
    /// <summary><c>https://www.google.com/maps/search/?api=1&amp;query=…</c>, null for an empty address.</summary>
    public static string? MapUrl(string? address) =>
        string.IsNullOrWhiteSpace(address) ? null : "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(address.Trim());

    /// <summary><c>https://wa.me/965XXXXXXXX</c> for an 8-digit Kuwaiti number, the digits as they are for an international one (10 to 15 digits), null otherwise.</summary>
    public static string? WhatsappUrl(string? phone)
    {
        var digits = new string((phone ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (digits.StartsWith("00", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }

        return digits.Length switch
        {
            8 => "https://wa.me/965" + digits,
            >= 10 and <= 15 => "https://wa.me/" + digits,
            _ => null,
        };
    }
}
