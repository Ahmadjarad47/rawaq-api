using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Public.Common;

namespace Rawaq.Application.Features.Aftersales.Public.Commands.SubmitPublicReview;

/// <summary>
/// R5 to R9 (spec 25): the customer's one review from the public page (anonymous). <c>Review.NotFound</c> (404, an unknown token or a link not sent yet), <c>Review.AlreadySubmitted</c> (409), <c>Review.Expired</c> (410),
/// <c>Review.Invalid</c> (400, <c>failedRules</c>). The answer carries the Google review link of the settings for every rating; a rating of 2 or less also notifies the staff holding <c>aftersales.view</c>.
/// </summary>
public sealed record SubmitPublicReviewCommand(string Token, int? Rating, string? Comment, string? DisplayName, bool ConsentPublish) : ICommand<PublicReviewSubmitResponse>, ITransactionalCommand;
