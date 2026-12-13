namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>
/// What the anonymous review page reads (spec 25 R4): the state, the company name (Arabic and English), how many doors the order had and the install day. Once submitted it also has the stars given and the Google review
/// link (the same for every rating, R8). It has no customer name, no phone, no price and no order number.
/// </summary>
public sealed record PublicReviewResponse(PublicReviewState State, string CompanyName, string CompanyNameEn, int DoorCount, DateOnly InstalledOn, int? Rating, string? GoogleReviewUrl);
