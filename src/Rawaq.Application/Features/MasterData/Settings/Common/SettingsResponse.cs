using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Common;

/// <summary>The settings document as the admin reads it. One <c>version</c> for the whole document (all the pages). <c>Tracking</c> (part 27) holds the tracking message switches. <c>Commission</c> (part 24) is filled only for a caller with accounting.view: by GET /settings and by the commission update.</summary>
public sealed record SettingsResponse(
    SizeLimits Sizes,
    IReadOnlyList<SizePreset> Presets,
    ContactInfo Contact,
    ProductionSettings Production,
    PlanningSettings Planning,
    CompanyInfo Company,
    MessagingSettingsResponse Messaging,
    MarginSettings Margin,
    QuoteSettingsResponse Quotes,
    AftersalesSettings Aftersales,
    ReviewSettings Reviews,
    CommissionSettings? Commission,
    FileSettings Files,
    uint Version,
    TrackingSettings Tracking);
