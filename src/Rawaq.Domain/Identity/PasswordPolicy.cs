using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Rawaq.Domain.Identity;

/// <summary>R13: at least 8 characters with an upper case, a lower case, a digit and a symbol.</summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public const string Length = "length";
    public const string Upper = "upper";
    public const string Lower = "lower";
    public const string Digit = "digit";
    public const string Symbol = "symbol";

    private const string UpperSet = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string LowerSet = "abcdefghijkmnpqrstuvwxyz";
    private const string DigitSet = "23456789";
    private const string SymbolSet = "!@#$%&*?";

    /// <summary>The rules the password fails (empty when it is valid).</summary>
    public static IReadOnlyList<string> FailedRules(string? password)
    {
        var text = password ?? string.Empty;
        var failed = new List<string>();
        if (text.Length < MinLength)
        {
            failed.Add(Length);
        }

        if (!text.Any(c => c is >= 'A' and <= 'Z'))
        {
            failed.Add(Upper);
        }

        if (!text.Any(c => c is >= 'a' and <= 'z'))
        {
            failed.Add(Lower);
        }

        if (!text.Any(c => c is >= '0' and <= '9'))
        {
            failed.Add(Digit);
        }

        if (!text.Any(c => !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9')))
        {
            failed.Add(Symbol);
        }

        return failed;
    }

    /// <summary>A temporary password (default 12 characters) that always satisfies the policy; shuffled with a CSPRNG.</summary>
    public static string GenerateTemporary(int length = 12)
    {
        var all = UpperSet + LowerSet + DigitSet + SymbolSet;
        var size = Math.Max(length, MinLength);
        var chars = new List<char>(size)
        {
            Pick(UpperSet),
            Pick(LowerSet),
            Pick(DigitSet),
            Pick(SymbolSet),
        };

        while (chars.Count < size)
        {
            chars.Add(Pick(all));
        }

        RandomNumberGenerator.Shuffle(CollectionsMarshal.AsSpan(chars));
        return new string([.. chars]);
    }

    private static char Pick(string set) => set[RandomNumberGenerator.GetInt32(set.Length)];
}
