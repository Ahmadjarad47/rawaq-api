namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>An approved review on the public site (R13): the short display name, the stars, the words, the city, the family and the day. No phone, no order number, no full name.</summary>
public sealed record PublicReviewItem(string DisplayName, int Rating, string? Comment, string? City, string? Family, DateOnly SubmittedOn);
