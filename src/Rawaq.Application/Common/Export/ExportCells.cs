using System.Globalization;

namespace Rawaq.Application.Common.Export;

/// <summary>The CSV text of a cell, exactly as the exports had it before Excel existed (money 0.000, dates yyyy-MM-dd, instants round-trip).</summary>
public static class ExportCells
{
    public static string ToCsv(ExportColumnType type, object? value) => value switch
    {
        null => string.Empty,
        ExportStatus s => s.Key,
        ExportToned t => ToCsv(type, t.Value),
        decimal d when type == ExportColumnType.Percent => d.ToString("0.00", CultureInfo.InvariantCulture),
        decimal d when type == ExportColumnType.Money => d.ToString("0.000", CultureInfo.InvariantCulture),
        decimal d => d.ToString("0.###", CultureInfo.InvariantCulture),
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset t => t.ToString("O", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };
}
