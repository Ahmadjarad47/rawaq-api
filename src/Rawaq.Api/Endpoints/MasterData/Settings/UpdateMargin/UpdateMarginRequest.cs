namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateMargin;

/// <summary>Margin watch settings (part 23, R15): the limit (0..90, two decimals), the look-back days (1..365) and whether a purchase order receipt updates the cost.</summary>
public sealed record UpdateMarginRequest(decimal MinMarginPercent, int LookbackDays, bool CostFromReceipt);
