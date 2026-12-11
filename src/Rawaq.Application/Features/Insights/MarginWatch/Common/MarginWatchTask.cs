using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>R12 (part 23): the daily margin scan, a safety net for what the immediate check cannot see (an edited cost profile, a changed price). Runs with the other daily tasks of part 18.</summary>
internal sealed class MarginWatchTask(MarginAlerts alerts) : IDailyTask
{
    public const string TaskCode = "margin-watch";

    public string Code => TaskCode;

    public LocalizedText Name => new("فحص الهامش اليومي", "Daily margin scan");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var told = await alerts.ScanAllAsync(day, ct);
        return new DailyTaskResult(told == 0 ? "لا بنود جديدة تحت حد الهامش" : $"{told} بند جديد تحت حد الهامش");
    }
}
