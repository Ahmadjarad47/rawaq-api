namespace Rawaq.Domain.Common;

/// <summary>
/// The search normalisation (spec 04 R9): lower-case, alef forms to plain alef, alef maqsura to ya, ta marbuta to ha. The same translation is the
/// generated <c>name_search</c> column in PostgreSQL (<see cref="SqlTranslate"/>), so a normalised query meets a normalised name.
/// </summary>
public static class ArabicSearch
{
    public const string From = "أإآٱىة";
    public const string To = "اااايه";

    /// <summary>The SQL that makes a column searchable, as used by the generated columns.</summary>
    public static string SqlTranslate(string column) => $"translate(lower({column}), '{From}', '{To}')";

    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var lower = text.Trim().ToLowerInvariant();
        return string.Create(lower.Length, lower, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                var index = From.IndexOf(source[i], StringComparison.Ordinal);
                span[i] = index < 0 ? source[i] : To[index];
            }
        });
    }
}
