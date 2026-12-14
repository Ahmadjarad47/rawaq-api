using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>Field note errors (spec 17 R7).</summary>
public static class FieldNoteErrors
{
    public static readonly Error Invalid = Error.Validation("FieldNote.Invalid", "الملاحظة مطلوبة (حتى 500 حرف).");
}
