using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Reviews.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Commands.RequestReview;

/// <summary>
/// R12 (spec 25): sends (or sends again) the review request of an installed, not cancelled order. An order that has no review row yet (an old one) gets it. The link validity starts again; at most three requests.
/// <c>Review.OrderNotInstalled</c> (409), <c>Review.TooManyRequests</c> (409), <c>Review.AlreadySubmitted</c> (409), <c>Review.NoRecipient</c> (409).
/// </summary>
public sealed record RequestReviewCommand(Guid OrderId) : ICommand<RequestReviewResponse>, ITransactionalCommand;
