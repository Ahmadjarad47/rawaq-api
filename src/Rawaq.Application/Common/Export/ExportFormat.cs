using Rawaq.Domain.Common;

namespace Rawaq.Application.Common.Export;

public enum ExportFormat
{
    Csv = 0,
    Xlsx = 1,
}

public static class ExportFormats
{
    public const string CsvContentType = "text/csv; charset=utf-8";
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>R9: empty or csv is CSV, xlsx is Excel (any case); anything else is Export.InvalidFormat.</summary>
    public static Result<ExportFormat> Parse(string? format) => format?.Trim().ToLowerInvariant() switch
    {
        null or "" or "csv" => ExportFormat.Csv,
        "xlsx" => ExportFormat.Xlsx,
        _ => ExportErrors.InvalidFormat,
    };
}
