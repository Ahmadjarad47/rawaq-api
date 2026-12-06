using System.Text;

namespace Rawaq.Application.Common.Csv;

/// <summary>Builds the CSV the exports return: every cell quoted, quotes doubled, CRLF rows, UTF-8 BOM first.</summary>
public static class CsvBuilder
{
    public static CsvFile Build(string fileName, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string?>> rows)
    {
        var text = new StringBuilder();
        AppendRow(text, header);
        foreach (var row in rows)
        {
            text.Append("\r\n");
            AppendRow(text, row);
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(text.ToString());
        return new CsvFile(fileName, [.. preamble, .. body]);
    }

    private static void AppendRow(StringBuilder text, IReadOnlyList<string?> cells)
    {
        for (var i = 0; i < cells.Count; i++)
        {
            if (i > 0)
            {
                text.Append(',');
            }

            text.Append('"').Append(Neutralize(cells[i] ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
        }
    }

    /// <summary>A cell that starts like a formula would run in Excel (CSV injection): prefix a quote.</summary>
    private static string Neutralize(string cell) =>
        cell.Length > 0 && cell[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + cell : cell;
}
