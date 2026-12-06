using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog;

/// <summary>Bill of materials errors (spec 03 section 4).</summary>
public static class BomErrors
{
    public static readonly Error NotFound = Error.NotFound("Bom.NotFound", "لا توجد قائمة مواد لهذا المنتج.");

    /// <summary>R11.</summary>
    public static readonly Error LineItemRequired = Error.Validation("Bom.LineItemRequired", "كل بند يحتاج مادة.");

    /// <summary>R11.</summary>
    public static readonly Error QtyInvalid = Error.Validation("Bom.QtyInvalid", "كمية البند أكبر من صفر (حتى 4 خانات عشرية).");

    /// <summary>R11.</summary>
    public static readonly Error WasteInvalid = Error.Validation("Bom.WasteInvalid", "نسبة الهدر من 0 إلى 100.");

    /// <summary>R11.</summary>
    public static readonly Error DuplicateItem = Error.Validation("Bom.DuplicateItem", "المادة نفسها مكررة في أكثر من بند. اجمع الكميات في بند واحد.");

    /// <summary>R11.</summary>
    public static readonly Error TooManyLines = Error.Validation("Bom.TooManyLines", "حد أقصى 100 بند لكل قائمة مواد.");

    /// <summary>R12.</summary>
    public static readonly Error MinutesInvalid = Error.Validation("Bom.MinutesInvalid", "دقائق كل مرحلة من 0 إلى 9999 (خانتان عشريتان).");

    /// <summary>R13. <c>itemIds</c> lists the materials that were not found.</summary>
    public static Error UnknownStockItem(IReadOnlyList<Guid> itemIds) =>
        Error.Failure("Bom.UnknownStockItem", "مادة أو أكثر غير موجودة في المخزون.").WithExtension("itemIds", itemIds);
}
