namespace Rawaq.Application.Features.MasterData.Settings.Common;

/// <summary>The messaging section of the settings (part 18): the editable values and, read only, whether the WhatsApp Cloud API and SMTP are configured on the server.</summary>
public sealed record MessagingSettingsResponse(int DailyTasksHour, bool DigestEnabled, bool DigestEmail, string CustomerMessageLang, bool WhatsappEnabled, bool EmailEnabled);
