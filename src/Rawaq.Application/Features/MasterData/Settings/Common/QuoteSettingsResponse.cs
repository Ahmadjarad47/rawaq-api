namespace Rawaq.Application.Features.MasterData.Settings.Common;

/// <summary>The quotes section of the settings (part 22): validity days, first follow-up days, the expiring window and the reminder limit.</summary>
public sealed record QuoteSettingsResponse(int ValidDays, int FollowupDays, int ExpiringDays, int ReminderMax);
