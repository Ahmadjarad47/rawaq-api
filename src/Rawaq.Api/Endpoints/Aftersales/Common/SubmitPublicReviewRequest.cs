using Rawaq.Api.Infrastructure;

namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a public review (spec 25 R5): the stars (1 to 5), the comment, the name to show and whether the customer agrees to publish it. <c>website</c> is the hidden bot trap and must stay empty.</summary>
public sealed record SubmitPublicReviewRequest(int? Rating, string? Comment, string? DisplayName, bool ConsentPublish, string? Website) : IHoneypotRequest;
