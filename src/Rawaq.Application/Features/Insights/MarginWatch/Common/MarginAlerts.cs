using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>
/// The staff notifications of the margin watch (spec 23 R11 to R13), added through <see cref="INotifier"/> in the caller's transaction (nothing is saved here). <see cref="AfterCostChangeAsync"/> tells,
/// right after a cost change was written, how many lines it pushed under the limit (one notification per material); <see cref="ScanAllAsync"/> is the daily safety net. The lines already told about
/// are remembered in <c>margin_alert_marks</c> (R13): a line is told once while it stays under the limit, and again if it recovers and drops later.
/// </summary>
internal sealed class MarginAlerts(MarginWatchLoader loader, IApplicationDbContext db, INotifier notifier, IClock clock)
{
    public const string DroppedKind = "margin-dropped";
    public const string DailyKind = "margin-daily";

    /// <summary>R11: the lines that went under the limit because of this change (they were not under it with the item at its old cost) get one notification for the material, once for each change.</summary>
    public async Task AfterCostChangeAsync(CostChange change, string itemName, CancellationToken cancellationToken)
    {
        var data = await loader.LoadAsync(change.StockItemId, cancellationToken);
        var now = data.Evaluate(withDrivers: false);
        if (now.Count == 0)
        {
            return;
        }

        var before = data.Evaluate(id => id == change.StockItemId ? change.OldCost : null, withDrivers: false);
        var wasBelow = before.Where(l => l.Below).Select(l => l.Row.LineId).ToHashSet();
        var marks = await TrackMarksAsync(cancellationToken);

        ClearRecovered(marks, now);
        var entered = now.Where(l => l.Below && !wasBelow.Contains(l.Row.LineId) && !IsMarked(marks, l)).ToList();
        if (entered.Count == 0)
        {
            return;
        }

        Mark(entered);
        var min = Format(data.Settings.MinMarginPercent);
        await notifier.NotifyAsync(
            new NotificationDraft(
                DroppedKind,
                NotificationSeverity.Warn,
                new LocalizedText($"ارتفاع سعر {itemName} نزّل الهامش", $"{itemName} price rise cut margins"),
                new LocalizedText(
                    $"ارتفاع سعر {itemName} نزّل هامش {entered.Count} بند تحت {min}%.",
                    $"The price rise of {itemName} pushed the margin of {entered.Count} line(s) under {min}%."),
                MarginWatchKinds.Link,
                Permissions.AccountingView,
                null,
                "stock-items",
                change.StockItemId,
                $"margin:{change.StockItemId}:{change.Id}"),
            cancellationToken);
    }

    /// <summary>R12 and R13: the daily scan. Lines that are back above the limit (or gone) lose their mark; the lines under the limit that were not told about yet make one summary notification. Returns how many there were.</summary>
    public async Task<int> ScanAllAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var data = await loader.LoadAsync(null, cancellationToken);
        var lines = data.Evaluate(withDrivers: false);
        var marks = await TrackMarksAsync(cancellationToken);

        var below = lines.Where(l => l.Below).ToList();
        var belowKeys = below.Select(l => (l.Row.Kind, l.Row.LineId)).ToHashSet();
        foreach (var gone in marks.Where(m => !belowKeys.Contains((m.Kind, m.LineId))).ToList())
        {
            db.MarginAlertMarks.Remove(gone);
        }

        var fresh = below.Where(l => !IsMarked(marks, l)).ToList();
        if (fresh.Count == 0)
        {
            return 0;
        }

        Mark(fresh);
        var worst = fresh.OrderBy(l => l.Row.Margin).First().Row;
        var min = Format(data.Settings.MinMarginPercent);
        await notifier.NotifyAsync(
            new NotificationDraft(
                DailyKind,
                NotificationSeverity.Warn,
                new LocalizedText($"{fresh.Count} بند تحت حد الهامش", $"{fresh.Count} line(s) under the margin limit"),
                new LocalizedText(
                    $"{fresh.Count} بند هامشه تحت {min}%؛ أسوأ هامش {Format(worst.Margin)}% ({worst.DocNo}).",
                    $"{fresh.Count} line(s) are under a {min}% margin; the worst is {Format(worst.Margin)}% ({worst.DocNo})."),
                MarginWatchKinds.Link,
                Permissions.AccountingView,
                null,
                null,
                null,
                $"margin-daily:{day:yyyy-MM-dd}"),
            cancellationToken);
        return fresh.Count;
    }

    /// <summary>Loads every mark so the context tracks them; the tracked set (<c>Local</c>) then also holds the ones added before saving.</summary>
    private async Task<ICollection<MarginAlertMark>> TrackMarksAsync(CancellationToken cancellationToken)
    {
        _ = await db.MarginAlertMarks.ToListAsync(cancellationToken);
        return db.MarginAlertMarks.Local;
    }

    private static bool IsMarked(ICollection<MarginAlertMark> marks, MarginLine line) =>
        marks.Any(m => m.Kind == line.Row.Kind && m.LineId == line.Row.LineId);

    private void ClearRecovered(ICollection<MarginAlertMark> marks, IReadOnlyList<MarginLine> evaluated)
    {
        var recovered = evaluated.Where(l => !l.Below).Select(l => (l.Row.Kind, l.Row.LineId)).ToHashSet();
        foreach (var mark in marks.Where(m => recovered.Contains((m.Kind, m.LineId))).ToList())
        {
            db.MarginAlertMarks.Remove(mark);
        }
    }

    private void Mark(IEnumerable<MarginLine> lines)
    {
        foreach (var line in lines)
        {
            db.MarginAlertMarks.Add(new MarginAlertMark(line.Row.Kind, line.Row.LineId, clock.UtcNow));
        }
    }

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
