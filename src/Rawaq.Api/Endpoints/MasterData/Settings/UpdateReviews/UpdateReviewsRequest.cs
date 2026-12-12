namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateReviews;

/// <summary>Review settings (part 25): requests on or off, the delay days (0 to 14), the days a link works (7 to 180) and the Google review link (https, up to 300, optional).</summary>
public sealed record UpdateReviewsRequest(bool Enabled, int DelayDays, int LinkValidDays, string? GoogleReviewUrl);
