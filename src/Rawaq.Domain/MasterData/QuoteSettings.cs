namespace Rawaq.Domain.MasterData;

/// <summary>
/// The quote follow-up settings (part 22): how many days a new quote holds, the days to the first follow-up (and between contacts), how many days before the end it counts as «expiring», and
/// how many reminders one quote may get. A change affects new quotes only (R16).
/// </summary>
public sealed record QuoteSettings(int ValidDays, int FollowupDays, int ExpiringDays, int ReminderMax)
{
    public static QuoteSettings Defaults { get; } = new(14, 2, 3, 2);
}
