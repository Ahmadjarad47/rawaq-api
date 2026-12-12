using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.Reviews.Commands.ModerateReview;

/// <summary>
/// R10 and R11 (spec 25): <c>approve</c> (a submitted or hidden review whose customer agreed to publish) or <c>hide</c> (a submitted or approved one), with an internal note up to 300 characters. If-Match on the review.
/// <c>Review.NoConsent</c> (409), <c>Review.InvalidTransition</c> (409). The customer's stars and words are never edited.
/// </summary>
public sealed record ModerateReviewCommand(Guid Id, ReviewModeration? Action, string? Note, uint ExpectedVersion) : ICommand<ReviewResponse>, ITransactionalCommand;
