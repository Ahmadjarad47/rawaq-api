using System.Text;

namespace Rawaq.Domain.Common;

/// <summary>
/// Spec 15 R8, shared by the attachments and the product media (spec 28 section 2.1): the name a browser gave an uploaded file, made safe to keep and show.
/// </summary>
public static class UploadedFileName
{
    /// <summary>
    /// The last part of <paramref name="name"/> (no folders), without control characters or <c>"&lt;&gt;|:*?</c>, with <paramref name="extension"/> in place of its own, and at most
    /// <paramref name="maxLength"/> characters. An empty name becomes <paramref name="fallbackStem"/>.
    /// </summary>
    public static string Clean(string? name, string extension, string fallbackStem, int maxLength)
    {
        var raw = name ?? string.Empty;
        var slash = Math.Max(raw.LastIndexOf('/'), raw.LastIndexOf('\\'));
        raw = slash >= 0 ? raw[(slash + 1)..] : raw;

        var clean = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            if (!char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?'))
            {
                clean.Append(c);
            }
        }

        var text = clean.ToString().Trim().Trim('.');
        var dot = text.LastIndexOf('.');
        var stem = (dot > 0 ? text[..dot] : text).Trim();
        if (stem.Length == 0)
        {
            stem = fallbackStem;
        }

        var suffix = "." + extension;
        if (stem.Length + suffix.Length > maxLength)
        {
            stem = stem[..(maxLength - suffix.Length)];
        }

        return stem + suffix;
    }
}
