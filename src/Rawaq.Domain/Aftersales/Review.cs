using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Domain.Aftersales;

/// <summary>
/// The review of one installed order (<c>aftersales.reviews</c>, spec 25): one per order. It is prepared when the order reaches the Installed stage (<c>pending</c>), the customer gets a private link after a delay
/// (<c>requested</c>), rates 1 to 5 once from the public page (<c>submitted</c>), and the office publishes it (<c>approved</c>, only with the customer's consent) or hides it. The office never edits the customer's words.
/// </summary>
public sealed class Review : AuditableEntity
{
    public const int MaxComment = 1000;
    public const int MaxDisplayName = 60;
    public const int MaxNote = 300;
    public const int MaxRequests = 3;
    public const int MinRating = 1;
    public const int MaxRating = 5;

    /// <summary>A review with this rating or lower raises an alert for the office (R9).</summary>
    public const int LowRating = 2;

    private Review()
    {
    }

    public Guid OrderId { get; private set; }

    /// <summary>The team of the last done installation job (a snapshot).</summary>
    public Guid? TeamId { get; private set; }

    /// <summary>32 lower-case hex characters (a random v4 GUID): the only key of the public page. Same shape as the door token of part 19.</summary>
    public string PublicToken { get; private set; } = string.Empty;

    public ReviewStatus Status { get; private set; }

    public DateOnly InstalledOn { get; private set; }

    public DateTimeOffset? RequestedAt { get; private set; }

    /// <summary>How many request messages were queued (0 to 3).</summary>
    public short RequestCount { get; private set; }

    /// <summary>The last day the link works: the day of the last request plus the link validity of the settings.</summary>
    public DateOnly? ExpiresOn { get; private set; }

    public short? Rating { get; private set; }

    public string? Comment { get; private set; }

    public string? DisplayName { get; private set; }

    public bool ConsentPublish { get; private set; }

    /// <summary>The city of the customer when the review was prepared (shown on the site).</summary>
    public string? City { get; private set; }

    /// <summary>The family of the product most of the order is made of (shown on the site).</summary>
    public string? Family { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? ModeratedAt { get; private set; }

    public Guid? ModeratedBy { get; private set; }

    /// <summary>An internal note of the moderator; never public.</summary>
    public string? ModerationNote { get; private set; }

    /// <summary>A fresh public token: a random GUID without dashes.</summary>
    public static string NewToken() => Guid.NewGuid().ToString("N");

    /// <summary>R1: a new pending review for an installed order.</summary>
    public static Review Prepare(ReviewDraft d) => new()
    {
        OrderId = d.OrderId,
        TeamId = d.TeamId,
        PublicToken = NewToken(),
        Status = ReviewStatus.Pending,
        InstalledOn = d.InstalledOn,
        City = CrmRules.Clean(d.City),
        Family = CrmRules.Clean(d.Family),
    };

    /// <summary>Submitted, approved or hidden: the customer already rated.</summary>
    public bool IsSubmitted => Status is ReviewStatus.Submitted or ReviewStatus.Approved or ReviewStatus.Hidden;

    /// <summary>R7: the link is past its last day (a review that has no expiry never expires).</summary>
    public bool IsExpired(DateOnly today) => ExpiresOn is { } last && today > last;

    /// <summary>R12: another request message may be queued (up to three).</summary>
    public bool CanRequestAgain => !IsSubmitted && RequestCount < MaxRequests;

    /// <summary>
    /// R2 and R12: a request message was queued today. A pending review becomes requested; the count goes up and the link validity starts again from today. The caller checked <see cref="CanRequestAgain"/>.
    /// </summary>
    public void MarkRequested(DateTimeOffset now, DateOnly today, int linkValidDays)
    {
        Status = ReviewStatus.Requested;
        RequestedAt = now;
        RequestCount++;
        ExpiresOn = today.AddDays(linkValidDays);
    }

    /// <summary>R5: the rating (1 to 5), the comment (1000) and the display name (60). Returns <c>Review.Invalid</c> with the rules that failed.</summary>
    public static Result Validate(ReviewSubmission s)
    {
        var failed = new List<string>();
        if (s.Rating is < MinRating or > MaxRating)
        {
            failed.Add("rating");
        }

        if ((s.Comment?.Trim().Length ?? 0) > MaxComment)
        {
            failed.Add("comment");
        }

        if ((s.DisplayName?.Trim().Length ?? 0) > MaxDisplayName)
        {
            failed.Add("displayName");
        }

        return failed.Count == 0 ? Result.Success() : ReviewErrors.Invalid(failed);
    }

    /// <summary>
    /// R5, R6, R7: the customer's one submission. A pending review is not open yet (the caller answers 404 first), a submitted one is <c>AlreadySubmitted</c>, one past its last day is <c>Expired</c>.
    /// <paramref name="defaultName"/> is the first name of the customer, used when no display name came.
    /// </summary>
    public Result Submit(ReviewSubmission s, string defaultName, DateTimeOffset now, DateOnly today)
    {
        if (IsSubmitted)
        {
            return ReviewErrors.AlreadySubmitted;
        }

        if (Status == ReviewStatus.Pending)
        {
            return ReviewErrors.NotFound;
        }

        if (IsExpired(today))
        {
            return ReviewErrors.Expired;
        }

        if (Validate(s) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        Rating = (short)s.Rating;
        Comment = CrmRules.Clean(s.Comment);
        DisplayName = CrmRules.Clean(s.DisplayName) ?? CrmRules.Clean(defaultName);
        ConsentPublish = s.ConsentPublish;
        SubmittedAt = now;
        Status = ReviewStatus.Submitted;
        return Result.Success();
    }

    /// <summary>R10 and R11: approve (a submitted or hidden review, with the consent) or hide (a submitted or approved one), with an internal note. The customer's words and stars are never touched.</summary>
    public Result Moderate(ReviewModeration action, string? note, DateTimeOffset now, Guid? by)
    {
        var cleaned = CrmRules.Clean(note);
        if (cleaned is { Length: > MaxNote })
        {
            return ReviewErrors.NoteTooLong;
        }

        if (action == ReviewModeration.Approve)
        {
            if (Status is not (ReviewStatus.Submitted or ReviewStatus.Hidden))
            {
                return ReviewErrors.InvalidTransition;
            }

            if (!ConsentPublish)
            {
                return ReviewErrors.NoConsent;
            }

            Status = ReviewStatus.Approved;
        }
        else
        {
            if (Status is not (ReviewStatus.Submitted or ReviewStatus.Approved))
            {
                return ReviewErrors.InvalidTransition;
            }

            Status = ReviewStatus.Hidden;
        }

        ModeratedAt = now;
        ModeratedBy = by;
        ModerationNote = cleaned;
        return Result.Success();
    }
}
