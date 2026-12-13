using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Common;

internal static class SettingsMapping
{
    /// <summary>The settings document. The commission rates (part 24) are put in only on request (<paramref name="withCommission"/>): the GET and the commission update, where the endpoint then hides them from a caller without accounting.view.</summary>
    public static SettingsResponse ToResponse(this AppSettings settings, bool withCommission = false) =>
        new(
            settings.Sizes, settings.Presets, settings.Contact, settings.Production, settings.Planning, settings.Company,
            new MessagingSettingsResponse(
                settings.DailyTasksHour, settings.DigestEnabled, settings.DigestEmail, settings.CustomerMessageLang, MessagingChannelStatus.WhatsApp, MessagingChannelStatus.Email),
            settings.Margin,
            new QuoteSettingsResponse(settings.QuoteValidDays, settings.QuoteFollowupDays, settings.QuoteExpiringDays, settings.QuoteReminderMax),
            settings.Aftersales,
            settings.Reviews,
            withCommission ? settings.Commission : null,
            settings.Files,
            settings.Version,
            settings.Tracking);
}
