namespace Rawaq.Application.Common.Export;

/// <summary>The grey subtitle line of an Excel export: the filters in use as label = value parts, or "no filters".</summary>
public static class ExportFilters
{
    public static string Describe(params (string Label, string? Value)[] parts)
    {
        var used = parts.Where(p => !string.IsNullOrWhiteSpace(p.Value)).Select(p => $"{p.Label} = {p.Value}").ToList();
        return used.Count == 0 ? "الفلاتر: بدون" : "الفلاتر: " + string.Join(" · ", used);
    }
}
