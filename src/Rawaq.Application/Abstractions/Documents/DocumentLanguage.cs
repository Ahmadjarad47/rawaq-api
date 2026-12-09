using Rawaq.Domain.Common;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>The language of a PDF: Arabic (right to left) or English (left to right).</summary>
public enum DocumentLanguage
{
    Ar = 0,
    En = 1,
}

public static class DocumentLanguages
{
    /// <summary>R8: empty or ar is Arabic, en is English (any case); anything else is Document.InvalidLang.</summary>
    public static Result<DocumentLanguage> Parse(string? lang) => lang?.Trim().ToLowerInvariant() switch
    {
        null or "" or "ar" => DocumentLanguage.Ar,
        "en" => DocumentLanguage.En,
        _ => ExportErrors.InvalidLang,
    };
}
