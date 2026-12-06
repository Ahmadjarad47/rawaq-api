namespace Rawaq.Domain.Common;

/// <summary>Foundation error catalog (spec 00 section 6).</summary>
public static class CommonErrors
{
    /// <summary>R7.</summary>
    public static readonly Error InvalidCursor = Error.Validation("Paging.InvalidCursor", "مؤشر الصفحة غير صالح.");
}
