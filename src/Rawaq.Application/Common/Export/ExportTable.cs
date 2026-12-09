namespace Rawaq.Application.Common.Export;

/// <summary>
/// The one tabular model both writers read (spec 13 section 6.3): the CSV and the Excel of a list come from the same rows. A cell is a
/// string, decimal, int, long, DateOnly, DateTimeOffset or ExportStatus (or null) matching its column's type.
/// </summary>
public sealed record ExportTable(
    string Title,
    string Filters,
    IReadOnlyList<ExportColumn> Columns,
    IReadOnlyList<IReadOnlyList<object?>> Rows);
