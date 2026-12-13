namespace Rawaq.Domain.Common;

/// <summary>Errors of the document and export endpoints (spec 13 section 4).</summary>
public static class ExportErrors
{
    /// <summary>R9.</summary>
    public static readonly Error InvalidFormat = Error.Validation("Export.InvalidFormat", "صيغة التصدير: csv أو xlsx.");

    /// <summary>R8.</summary>
    public static readonly Error InvalidLang = Error.Validation("Document.InvalidLang", "لغة المستند: ar أو en.");

    /// <summary>Spec 19 R20: the sticker layout is a4-24 or label-100x60.</summary>
    public static readonly Error InvalidLayout = Error.Validation("Document.InvalidLayout", "شكل الورقة: a4-24 أو label-100x60.");
}
