namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>The answer of a review submit: the Google review link of the settings for EVERY review, whatever its stars (R8: no review gating), or null when the link is not set.</summary>
public sealed record PublicReviewSubmitResponse(string? GoogleReviewUrl);
