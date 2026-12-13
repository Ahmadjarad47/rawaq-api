namespace Rawaq.Application.Common.Export;

/// <summary>How a column's cells are written: CSV as plain text, Excel as a real number, date or colored status.</summary>
public enum ExportColumnType
{
    Text = 0,

    /// <summary>A decimal in dinars: three decimals (#,##0.000 in Excel).</summary>
    Money = 1,

    /// <summary>A decimal quantity: up to three decimals, none when whole.</summary>
    Number = 2,

    /// <summary>A whole int or long count.</summary>
    Count = 3,

    /// <summary>A DateOnly (a Kuwait business date).</summary>
    Date = 4,

    /// <summary>A DateTimeOffset instant (Kuwait time in Excel).</summary>
    DateTime = 5,

    /// <summary>An ExportStatus: the key in CSV, the label with its color in Excel.</summary>
    Status = 6,

    /// <summary>A percentage given in percent points (18.5 is 18.5%): two decimals in CSV, a real number with the <c>0.00%</c> format in Excel. A cell may be an <see cref="ExportToned"/>.</summary>
    Percent = 7,
}
