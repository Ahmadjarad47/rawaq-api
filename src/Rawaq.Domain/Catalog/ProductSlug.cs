using System.Text.RegularExpressions;

namespace Rawaq.Domain.Catalog;

/// <summary>The product <c>slug</c> (the public URL <c>/doors/{slug}</c>): lower-case latin words joined by dashes, at most 80 characters.</summary>
public static partial class ProductSlug
{
    public const int MaxLength = 80;
    public const string Pattern = "^[a-z0-9]+(-[a-z0-9]+)*$";

    public static bool IsValid(string? slug) => slug is { Length: >= 1 and <= MaxLength } && Valid().IsMatch(slug);

    /// <summary>R5: made from the English name; a taken slug gets <c>-2</c>, <c>-3</c>...; a short random one when the name has no latin letters.</summary>
    public static string Make(string? nameEn, IReadOnlyCollection<string> taken)
    {
        var slug = NonWord().Replace((nameEn ?? string.Empty).Trim().ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > MaxLength - 4)
        {
            slug = slug[..(MaxLength - 4)].Trim('-');
        }

        if (slug.Length == 0)
        {
            slug = "product-" + Guid.NewGuid().ToString("N")[..6];
        }

        var candidate = slug;
        for (var n = 2; taken.Contains(candidate, StringComparer.Ordinal); n++)
        {
            candidate = $"{slug}-{n}";
        }

        return candidate;
    }

    [GeneratedRegex(Pattern)]
    private static partial Regex Valid();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonWord();
}
