using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Common;

internal static class SettingsMapping
{
    public static SettingsResponse ToResponse(this AppSettings settings) =>
        new(settings.Sizes, settings.Presets, settings.Contact, settings.Production, settings.Planning, settings.Company, settings.Version);
}
