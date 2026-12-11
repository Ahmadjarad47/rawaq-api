namespace Rawaq.Domain.MasterData;

/// <summary>The notification and message settings (part 18): the hour of the daily tasks (Kuwait), the morning digest and the language of customer messages.</summary>
public sealed record MessagingSettings(int DailyTasksHour, bool DigestEnabled, bool DigestEmail, string CustomerMessageLang)
{
    public static MessagingSettings Defaults { get; } = new(7, true, false, "ar");
}
