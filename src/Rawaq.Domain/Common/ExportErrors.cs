namespace Rawaq.Domain.Common;

/// <summary>Errors of the document and export endpoints (spec 13 section 4).</summary>
public static class ExportErrors
{
    /// <summary>R9.</summary>
    public static readonly Error InvalidFormat = Error.Validation("Export.InvalidFormat", "صيغة التصدير: csv أو xlsx.");

    /// <summary>R8.</summary>
    public static readonly Error InvalidLang = Error.Validation("Document.InvalidLang", "لغة المستند: ar أو en.");
}
