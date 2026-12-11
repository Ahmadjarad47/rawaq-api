namespace Rawaq.Application.Common.Export;

/// <summary>One column: the CSV header (kept as the existing exports have it), the Arabic title of the Excel header, the type, and whether Excel totals it (money and counts).</summary>
public sealed record ExportColumn(string CsvHeader, string Title, ExportColumnType Type, bool Total = false);
