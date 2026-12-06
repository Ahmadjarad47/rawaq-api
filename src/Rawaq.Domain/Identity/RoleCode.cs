using System.Text.RegularExpressions;

namespace Rawaq.Domain.Identity;

/// <summary>The role <c>code</c>: lower-case latin letters, digits and dashes, 2 to 40 characters, fixed after creation.</summary>
public static partial class RoleCode
{
    public const string Pattern = "^[a-z0-9][a-z0-9-]{1,39}$";

    public static bool IsValid(string? code) => code is not null && Valid().IsMatch(code);

    /// <summary>
    /// Builds a code from a free label (the English name): latin letters/digits joined by dashes, at most 24 characters;
    /// falls back to a short random id; a taken code gets <c>-2</c>, <c>-3</c>...
    /// </summary>
    public static string From(string? text, IReadOnlyCollection<string> taken)
    {
        var slug = Slug().Replace((text ?? string.Empty).Trim().ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > 24)
        {
            slug = slug[..24].Trim('-');
        }

        if (slug.Length < 2)
        {
            slug = "r" + Guid.NewGuid().ToString("N")[..6];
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
