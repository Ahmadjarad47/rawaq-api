namespace Rawaq.Domain.MasterData;

/// <summary>The margin watch settings (part 23): the margin under which a line is listed, the days to look back for the material that caused a drop, and whether a purchase order receipt updates the cost.</summary>
public sealed record MarginSettings(decimal MinMarginPercent, int LookbackDays, bool CostFromReceipt)
{
    public static MarginSettings Defaults { get; } = new(25m, 30, true);
}
