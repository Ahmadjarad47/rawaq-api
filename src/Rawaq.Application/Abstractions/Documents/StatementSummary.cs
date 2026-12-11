namespace Rawaq.Application.Abstractions.Documents;

/// <summary>
/// The totals of a statement (spec 20 R23): what was invoiced and paid in the period, the retention not yet released, the closing balance and what is due now
/// (<c>max(0, closing - retention held)</c>).
/// </summary>
public sealed record StatementSummary(decimal Invoiced, decimal Paid, decimal RetentionHeld, decimal DueNow, decimal Closing);
