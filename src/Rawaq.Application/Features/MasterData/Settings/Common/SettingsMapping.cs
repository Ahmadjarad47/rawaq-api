using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Common;

internal static class SettingsMapping
{
    public static SettingsResponse ToResponse(this AppSettings settings) =>
        new(
            settings.Sizes, settings.Presets, settings.Contact, settings.Production, settings.Planning, settings.Company,
            new MessagingSettingsResponse(
                settings.DailyTasksHour, settings.DigestEnabled, settings.DigestEmail, settings.CustomerMessageLang, MessagingChannelStatus.WhatsApp, MessagingChannelStatus.Email),
            settings.Margin,
            new QuoteSettingsResponse(settings.QuoteValidDays, settings.QuoteFollowupDays, settings.QuoteExpiringDays, settings.QuoteReminderMax),
            settings.Aftersales,
            settings.Reviews,
            settings.Version);
}
