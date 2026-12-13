namespace Rawaq.Domain.Common;

/// <summary>
/// The search normalisation (spec 04 R9, extended by spec 14 R5): lower-case, alef forms to plain alef, alef maqsura to ya, ta marbuta to ha,
/// and the short vowels (tashkeel), the dagger alef and the tatweel removed. The same translation is the generated <c>name_search</c> columns and
/// the search expression indexes in PostgreSQL (<see cref="SqlTranslate"/>), so a normalised query meets a normalised name.
/// </summary>
public static class ArabicSearch
{
    /// <summary>The letters replaced, one to one with <see cref="To"/>.</summary>
    public const string From = "أإآٱىة";

    public const string To = "اااايه";

    /// <summary>
    /// The marks removed (spec 14 R5): fathatan, dammatan, kasratan, fatha, damma, kasra, shadda, sukun (U+064B..U+0652), the dagger alef (U+0670)
    /// and the tatweel (U+0640). In SQL they are the tail of the <c>translate</c> "from" list with no "to" letter, which PostgreSQL deletes.
    /// </summary>
    public const string Removed = "ًٌٍَُِّْٰـ";

    /// <summary>The SQL that makes a column (or an expression) searchable, as used by the generated columns and the search indexes.</summary>
    public static string SqlTranslate(string column) => $"translate(lower({column}), '{From}{Removed}', '{To}')";

    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var lower = text.Trim().ToLowerInvariant();
        var builder = new System.Text.StringBuilder(lower.Length);
        foreach (var c in lower)
        {
            if (Removed.Contains(c, StringComparison.Ordinal))
            {
                continue;
            }

            var index = From.IndexOf(c, StringComparison.Ordinal);
            builder.Append(index < 0 ? c : To[index]);
        }

        return builder.ToString();
    }
}
