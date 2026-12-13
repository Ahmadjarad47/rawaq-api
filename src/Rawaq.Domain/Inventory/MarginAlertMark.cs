namespace Rawaq.Domain.Inventory;

/// <summary>
/// Remembers that the staff was already told a quote line or an order item is under the margin limit (R13): one row for each line under the limit that was reported
/// (<c>inventory.margin_alert_marks</c>). The daily scan removes the mark of a line that is back above the limit (or gone), so a later drop is told again.
/// </summary>
public sealed class MarginAlertMark
{
    public const string Quote = "quote";
    public const string Order = "order";

    public MarginAlertMark(string kind, Guid lineId, DateTimeOffset at)
    {
        Kind = kind;
        LineId = lineId;
        MarkedAt = at;
    }

    private MarginAlertMark()
    {
    }

    /// <summary><see cref="Quote"/> or <see cref="Order"/>.</summary>
    public string Kind { get; private set; } = string.Empty;

    public Guid LineId { get; private set; }

    public DateTimeOffset MarkedAt { get; private set; }
}
