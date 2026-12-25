using System.Security.Cryptography;
using System.Text;

namespace Rawaq.Domain.Identity;

/// <summary>
/// The one-time codes that replace a lost phone. Ten of 50 random bits each, shown once and stored only as SHA-256
/// (random enough that a slow hash adds nothing).
/// </summary>
public static class RecoveryCodes
{
    public const int Count = 10;
    public const int Length = 10;

    /// <summary>The longest text accepted in a code field (room for spaces and dashes).</summary>
    public const int MaxInputLength = 32;

    /// <summary>32 characters without the lookalikes 0/O and 1/I.</summary>
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Printed as <c>XXXXX-XXXXX</c>.</summary>
    public static IReadOnlyList<string> Generate() =>
        [.. Enumerable.Range(0, Count).Select(_ => RandomNumberGenerator.GetString(Alphabet, Length).Insert(Length / 2, "-"))];

    public static string Hash(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));

    /// <summary>What the person typed, as one plain code: no spaces or dashes, upper case, Arabic digits as Latin ones.</summary>
    public static string Normalize(string? code)
    {
        var text = new StringBuilder();
        foreach (var c in code ?? string.Empty)
        {
            if (char.IsDigit(c))
            {
                text.Append((char)('0' + (int)char.GetNumericValue(c)));
            }
            else if (char.IsLetter(c))
            {
                text.Append(char.ToUpperInvariant(c));
            }
        }

        return text.ToString();
    }
}
