using Rawaq.Domain.Aftersales;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.Aftersales;

public sealed class ReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 12);

    private static Review Requested()
    {
        var review = Review.Prepare(new ReviewDraft(Guid.NewGuid(), Guid.NewGuid(), Today.AddDays(-1), "  حولي ", "pvc"));
        review.MarkRequested(Now, Today, 60);
        return review;
    }

    private static ReviewSubmission Good(int rating = 5, bool consent = true) => new(rating, "ممتاز", "أحمد", consent);

    [Fact]
    public void A_prepared_review_is_pending_with_a_32_hex_token_and_trimmed_snapshots()
    {
        var review = Review.Prepare(new ReviewDraft(Guid.NewGuid(), null, Today, "  حولي ", " "));

        Assert.Equal(ReviewStatus.Pending, review.Status);
        Assert.Matches("^[0-9a-f]{32}$", review.PublicToken);
        Assert.Equal("حولي", review.City);
        Assert.Null(review.Family);
        Assert.False(review.IsSubmitted);
    }

    [Fact]
    public void Requesting_sets_the_count_the_time_and_the_last_day_and_stops_after_three()
    {
        var review = Requested();

        Assert.Equal(ReviewStatus.Requested, review.Status);
        Assert.Equal(1, review.RequestCount);
        Assert.Equal(Today.AddDays(60), review.ExpiresOn);
        Assert.False(review.IsExpired(Today.AddDays(60)));
        Assert.True(review.IsExpired(Today.AddDays(61)));
        review.MarkRequested(Now, Today, 60);
        review.MarkRequested(Now, Today, 60);
        Assert.False(review.CanRequestAgain);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void A_rating_outside_one_to_five_is_refused_with_the_failed_rule(int rating)
    {
        var result = Requested().Submit(Good(rating), "أحمد", Now, Today);

        Assert.True(result.IsFailure);
        Assert.Equal("Review.Invalid", result.Error.Code);
        Assert.Equal(["rating"], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
    }

    [Fact]
    public void A_submit_keeps_the_words_defaults_the_name_and_happens_once()
    {
        var review = Requested();

        Assert.True(review.Submit(new ReviewSubmission(4, "  جيد  ", " ", false), "منى", Now, Today).IsSuccess);

        Assert.Equal(ReviewStatus.Submitted, review.Status);
        Assert.Equal((short)4, review.Rating);
        Assert.Equal("جيد", review.Comment);
        Assert.Equal("منى", review.DisplayName);
        Assert.False(review.ConsentPublish);
        Assert.Equal("Review.AlreadySubmitted", review.Submit(Good(), "منى", Now, Today).Error.Code);
    }

    [Fact]
    public void A_pending_review_is_not_found_and_an_expired_one_is_gone()
    {
        var pending = Review.Prepare(new ReviewDraft(Guid.NewGuid(), null, Today, null, null));
        Assert.Equal("Review.NotFound", pending.Submit(Good(), "x", Now, Today).Error.Code);
        Assert.Equal("Review.Expired", Requested().Submit(Good(), "x", Now, Today.AddDays(61)).Error.Code);
    }

    [Fact]
    public void Approve_needs_the_consent_and_hide_works_from_approved_and_the_stars_are_never_touched()
    {
        var withConsent = Requested();
        withConsent.Submit(Good(5, true), "x", Now, Today);
        var without = Requested();
        without.Submit(Good(5, false), "x", Now, Today);

        Assert.Equal("Review.NoConsent", without.Moderate(ReviewModeration.Approve, null, Now, null).Error.Code);
        Assert.True(withConsent.Moderate(ReviewModeration.Approve, "  تمت المراجعة ", Now, Guid.NewGuid()).IsSuccess);
        Assert.Equal(ReviewStatus.Approved, withConsent.Status);
        Assert.Equal("تمت المراجعة", withConsent.ModerationNote);
        Assert.Equal("Review.InvalidTransition", withConsent.Moderate(ReviewModeration.Approve, null, Now, null).Error.Code);
        Assert.True(withConsent.Moderate(ReviewModeration.Hide, null, Now, null).IsSuccess);
        Assert.Equal("Review.InvalidTransition", withConsent.Moderate(ReviewModeration.Hide, null, Now, null).Error.Code);
        Assert.True(withConsent.Moderate(ReviewModeration.Approve, null, Now, null).IsSuccess);
        Assert.Equal((short)5, withConsent.Rating);
        Assert.Equal("ممتاز", withConsent.Comment);
        Assert.Equal("Review.InvalidTransition", Requested().Moderate(ReviewModeration.Hide, null, Now, null).Error.Code);
        Assert.Equal("Review.NoteTooLong", withConsent.Moderate(ReviewModeration.Hide, new string('x', 301), Now, null).Error.Code);
    }

    [Theory]
    [InlineData("https://g.page/r/abc", true)]
    [InlineData("http://g.page/r/abc", false)]
    [InlineData("ftp://g.page", false)]
    [InlineData("not a url", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public void The_google_link_must_be_https_or_empty(string? url, bool valid)
    {
        var failed = AppSettings.FailedReviewRules(new ReviewSettings(true, 1, 60, url));

        Assert.Equal(valid, failed.Count == 0);
    }

    [Theory]
    [InlineData(0, 7, true)]
    [InlineData(14, 180, true)]
    [InlineData(15, 60, false)]
    [InlineData(1, 6, false)]
    [InlineData(1, 181, false)]
    [InlineData(-1, 60, false)]
    public void The_delay_and_the_link_validity_have_limits(int delay, int valid, bool ok) =>
        Assert.Equal(ok, AppSettings.FailedReviewRules(new ReviewSettings(true, delay, valid, null)).Count == 0);
}
