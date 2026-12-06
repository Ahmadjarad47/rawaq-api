using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog;

/// <summary>Cost profile errors (spec 03 section 4).</summary>
public static class CostProfileErrors
{
    public static readonly Error NotFound = Error.NotFound("CostProfile.NotFound", "لا يوجد ملف تكلفة لهذا المنتج.");

    /// <summary>R9. Rules: <c>material</c>, <c>labor</c>, <c>overhead</c>.</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("CostProfile.Invalid", "التكاليف صفر أو أكبر (3 خانات عشرية) ونسبة المصاريف العامة من 0 إلى 500.")
            .WithExtension("failedRules", failedRules);
}
