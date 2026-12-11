using System.Text.RegularExpressions;

namespace Rawaq.Domain.Messaging;

/// <summary>Placeholders (<c>{variable}</c>) of a template text and how they are filled (R7, R8).</summary>
public static partial class TemplateText
{
    public const int MaxLength = 1000;

    /// <summary>The variable names used by the text, in order, without repeats.</summary>
    public static IReadOnlyList<string> Variables(string? text) =>
        string.IsNullOrEmpty(text) ? [] : [.. Placeholder().Matches(text).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal)];

    /// <summary>R8: a missing variable becomes empty; values lose their surrounding spaces. Plain text, never HTML.</summary>
    public static string Render(string text, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(text, m => values.TryGetValue(m.Groups[1].Value, out var value) ? (value ?? string.Empty).Trim() : string.Empty);

    [GeneratedRegex(@"\{([A-Za-z][A-Za-z0-9]*)\}")]
    private static partial Regex Placeholder();
}
