using System.Text.RegularExpressions;

namespace Rawaq.Domain.Crm;

/// <summary>Field rules the customer, contact and quote share (R1, R2, R6): the e-mail shape and the phone digits.</summary>
public static partial class CrmRules
{
    public const int MinPhoneDigits = 7;
    public const int PhoneMaxLength = 30;
    public const int EmailMaxLength = 200;
    public const int NotesMaxLength = 2000;

    /// <summary>The shape the front end accepts: something, an at sign, something, a dot, something.</summary>
    public static bool IsEmail(string? email) => email is not null && email.Length <= EmailMaxLength && EmailShape().IsMatch(email.Trim());

    public static bool IsPhone(string? phone, int minDigits = MinPhoneDigits) =>
        phone is not null && phone.Trim().Length <= PhoneMaxLength && PhoneKey.Digits(phone).Length >= minDigits;

    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailShape();
}
