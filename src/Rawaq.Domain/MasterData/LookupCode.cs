using System.Text.RegularExpressions;

namespace Rawaq.Domain.MasterData;

/// <summary>The lookup <c>code</c>: the stable business key. Latin letters, digits, <c>_</c> and <c>-</c>, 1 to 40 characters.</summary>
public static partial class LookupCode
{
    public const int MaxLength = 40;
    public const string Pattern = "^[A-Za-z0-9][A-Za-z0-9_-]*$";

    public static bool IsValid(string? code) => code is { Length: >= 1 and <= MaxLength } && Valid().IsMatch(code);

    /// <summary>
    /// R8: a code from the first free-text candidate that has latin letters or digits (the English name, then the Arabic one): lower case,
    /// dashes between words, at most 24 characters; a short random id when none has; a taken code gets <c>-2</c>, <c>-3</c>...
    /// </summary>
    public static string Make(IEnumerable<string?> candidates, IReadOnlyCollection<string> taken)
    {
        var slug = candidates
            .Select(c => Slug().Replace((c ?? string.Empty).Trim().ToLowerInvariant(), "-").Trim('-'))
            .FirstOrDefault(s => s.Length > 0)
            ?? string.Empty;
        if (slug.Length > 24)
        {
            slug = slug[..24].Trim('-');
        }

        if (slug.Length == 0)
        {
            slug = "x" + Guid.NewGuid().ToString("N")[..5];
        }

        var code = slug;
        for (var n = 2; taken.Contains(code, StringComparer.Ordinal); n++)
        {
            code = $"{slug}-{n}";
        }

        return code;
    }

    [GeneratedRegex(Pattern)]
    private static partial Regex Valid();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex Slug();
}
