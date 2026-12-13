namespace Rawaq.Domain.Common;

/// <summary>Errors of the global search (spec 14 section 4).</summary>
public static class SearchErrors
{
    /// <summary>R1-R3. Rules: <c>q</c> (2..100 characters), <c>limit</c> (1..10), <c>types</c> (known group names).</summary>
    public static Error Invalid(IReadOnlyList<string> failedRules) =>
        Error.Validation("Search.Invalid", "نص البحث من حرفين إلى 100 حرف، وعدد النتائج لكل مجموعة من 1 إلى 10، وأسماء المجموعات من القائمة المعروفة.")
            .WithExtension("failedRules", failedRules);
}
