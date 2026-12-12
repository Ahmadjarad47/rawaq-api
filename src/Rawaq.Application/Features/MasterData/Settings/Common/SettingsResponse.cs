using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Common;

/// <summary>The settings document as the admin reads it. One <c>version</c> for the whole document (all the pages).</summary>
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
    uint Version);
