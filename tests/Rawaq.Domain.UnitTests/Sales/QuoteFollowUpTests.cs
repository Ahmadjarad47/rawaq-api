using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Sales;

/// <summary>Spec 22 R1 to R9: the schedule of a new quote, the contact, the follow-up and validity edits, the loss reason, the reminders and the derived «expired».</summary>
public sealed class QuoteFollowUpTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static QuoteDraft Contact() => new("زبون", "+965 9955 1234", null, "حولي", "أريد عرض سعر", QuoteSource.Contact, null);

    private static QuoteDraft Designer() => new("زبون", "+965 9955 1234", null, "حولي", null, QuoteSource.Configurator, null);

    private static QuoteLineDraft Line() => new(Guid.NewGuid(), "باب", "Door", "WPVC", "plain", "white", 100, 230, 2, 75m, []);

    private static Quote Inquiry(QuoteSchedule? schedule = null) => Quote.Create("Q-0001", Contact(), [], Now, schedule: schedule ?? QuoteSchedule.For(Today, 14, 2)).Value;

    private static Quote Open(QuoteSchedule? schedule = null) => Quote.Create("Q-0001", Designer(), [Line()], Now, schedule: schedule ?? QuoteSchedule.For(Today, 14, 2)).Value;

    private static QuoteStatusChange Change(string? reason = null, string? note = null) => new(Now, Today, 2, reason, note);

    [Fact]
    public void R1_a_new_quote_holds_for_the_valid_days_and_has_a_follow_up_after_the_follow_up_days()
    {
        var quote = Open(QuoteSchedule.For(Today, 30, 5));

        Assert.Equal(Today.AddDays(30), quote.ValidUntil);
        Assert.Equal(Today.AddDays(5), quote.FollowUpAt);
        Assert.Equal(0, quote.RemindersSent);
        Assert.Null(quote.LastContactAt);
    }

    [Fact]
    public void R1_without_a_schedule_the_defaults_count_from_the_kuwait_day()
    {
        var lateUtc = new DateTimeOffset(2026, 12, 7, 22, 0, 0, TimeSpan.Zero);

        var quote = Quote.Create("Q-0001", Contact(), [], lateUtc).Value;

        Assert.Equal(new DateOnly(2026, 12, 8).AddDays(14), quote.ValidUntil);
        Assert.Equal(new DateOnly(2026, 12, 8).AddDays(2), quote.FollowUpAt);
    }

    [Fact]
    public void R2_a_contact_on_a_new_quote_makes_it_contacted_and_moves_the_follow_up()
    {
        var quote = Open();

        var result = quote.LogContact(Now.AddHours(1), Today, 2, null, "اتصلت");

        Assert.True(result.IsSuccess);
        Assert.Equal(QuoteStatus.Contacted, quote.Status);
        Assert.Equal(Now.AddHours(1), quote.LastContactAt);
        Assert.Equal(Today.AddDays(2), quote.FollowUpAt);
        Assert.Equal(Now.AddHours(1), quote.StatusChangedAt);
    }

    [Fact]
    public void R2_a_next_follow_up_day_wins_over_the_default()
    {
        var quote = Open();

        Assert.True(quote.LogContact(Now, Today, 2, Today.AddDays(9), null).IsSuccess);

        Assert.Equal(Today.AddDays(9), quote.FollowUpAt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(91)]
    public void R3_the_next_follow_up_is_from_today_to_ninety_days(int offset)
    {
        var quote = Open();

        var result = quote.LogContact(Now, Today, 2, Today.AddDays(offset), null);

        Assert.True(result.IsFailure);
        Assert.Equal(["nextFollowUp"], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
        Assert.Equal(QuoteStatus.New, quote.Status);
    }

    [Fact]
    public void R3_the_note_is_at_most_300_characters()
    {
        var quote = Open();

        Assert.Equal(["note"], (IReadOnlyList<string>)quote.LogContact(Now, Today, 2, null, new string('ن', 301)).Error.Extensions!["failedRules"]!);
        Assert.True(quote.LogContact(Now, Today, 2, Today.AddDays(90), new string('ن', 300)).IsSuccess);
    }

    [Theory]
    [InlineData(QuoteStatus.Lost)]
    public void R2_a_closed_quote_takes_no_contact_follow_up_or_reminder(QuoteStatus closed)
    {
        var quote = Open();
        quote.ChangeStatus(closed, Change("price"), out _);

        Assert.Equal(QuoteErrors.Closed, quote.LogContact(Now, Today, 2, null, null).Error);
        Assert.Equal(QuoteErrors.Closed, quote.UpdateFollowUp(Today, Today, true, null, false, null).Error);
        Assert.Equal(QuoteErrors.Closed, quote.CheckCanRemind(2).Error);
    }

    [Fact]
    public void A_contact_message_is_not_an_offer_it_never_expires_and_has_no_reminder_but_can_be_followed_up()
    {
        var inquiry = Inquiry(QuoteSchedule.For(Today.AddDays(-20), 14, 2));

        Assert.False(inquiry.IsExpired(Today));
        Assert.Equal(QuoteErrors.InquiryReminder, inquiry.CheckCanRemind(2).Error);
        Assert.True(inquiry.LogContact(Now, Today, 2, null, "رددنا على سؤاله").IsSuccess);
    }

    [Fact]
    public void R4_the_follow_up_can_be_moved_or_cleared_and_the_validity_extended_even_when_expired()
    {
        var quote = Open(QuoteSchedule.For(Today.AddDays(-20), 14, 2));
        Assert.True(quote.IsExpired(Today));

        Assert.True(quote.UpdateFollowUp(Today, Today.AddDays(-20), true, null, true, Today.AddDays(7)).IsSuccess);

        Assert.Null(quote.FollowUpAt);
        Assert.Equal(Today.AddDays(7), quote.ValidUntil);
        Assert.False(quote.IsExpired(Today));
    }

    [Fact]
    public void R4_a_field_that_is_not_set_stays()
    {
        var quote = Open();
        var follow = quote.FollowUpAt;

        Assert.True(quote.UpdateFollowUp(Today, Today, false, null, true, Today.AddDays(20)).IsSuccess);

        Assert.Equal(follow, quote.FollowUpAt);
        Assert.Equal(Today.AddDays(20), quote.ValidUntil);
    }

    [Fact]
    public void R4_the_validity_is_from_the_creation_day_to_180_days_and_the_follow_up_from_today_to_90()
    {
        var quote = Open();

        Assert.Equal(["validUntil"], (IReadOnlyList<string>)quote.UpdateFollowUp(Today, Today, false, null, true, Today.AddDays(-1)).Error.Extensions!["failedRules"]!);
        Assert.Equal(["validUntil"], (IReadOnlyList<string>)quote.UpdateFollowUp(Today, Today, false, null, true, Today.AddDays(181)).Error.Extensions!["failedRules"]!);
        Assert.Equal(["validUntil"], (IReadOnlyList<string>)quote.UpdateFollowUp(Today, Today, false, null, true, null).Error.Extensions!["failedRules"]!);
        Assert.Equal(["followUpAt", "validUntil"], (IReadOnlyList<string>)quote.UpdateFollowUp(Today, Today, true, Today.AddDays(91), true, Today.AddDays(-1)).Error.Extensions!["failedRules"]!);
        Assert.True(quote.UpdateFollowUp(Today, Today, true, Today.AddDays(90), true, Today.AddDays(180)).IsSuccess);
    }

    [Fact]
    public void R5_a_loss_needs_a_reason_and_clears_the_follow_up()
    {
        var quote = Open();

        Assert.Equal(QuoteErrors.LostReasonRequired, quote.ChangeStatus(QuoteStatus.Lost, Change(), out _).Error);
        Assert.Equal(QuoteErrors.LostReasonRequired, quote.ChangeStatus(QuoteStatus.Lost, Change("  "), out _).Error);
        Assert.Equal(QuoteStatus.New, quote.Status);

        Assert.True(quote.ChangeStatus(QuoteStatus.Lost, Change("price", " غالي "), out var changed).IsSuccess);

        Assert.True(changed);
        Assert.Equal("price", quote.LostReason);
        Assert.Equal("غالي", quote.LostNote);
        Assert.Null(quote.FollowUpAt);
        Assert.False(quote.IsOpen);
    }

    [Fact]
    public void R5_the_loss_note_is_at_most_300_characters()
    {
        var quote = Open();

        Assert.Equal(["lostNote"], (IReadOnlyList<string>)quote.ChangeStatus(QuoteStatus.Lost, Change("price", new string('x', 301)), out _).Error.Extensions!["failedRules"]!);
    }

    [Fact]
    public void R6_reopening_clears_the_reason_and_sets_a_new_follow_up()
    {
        var quote = Open();
        quote.ChangeStatus(QuoteStatus.Lost, Change("price", "x"), out _);
        var later = Today.AddDays(10);

        Assert.True(quote.ChangeStatus(QuoteStatus.Contacted, new QuoteStatusChange(Now.AddDays(10), later, 2), out _).IsSuccess);

        Assert.Null(quote.LostReason);
        Assert.Null(quote.LostNote);
        Assert.Equal(later.AddDays(2), quote.FollowUpAt);
        Assert.Null(quote.LastContactAt);
    }

    [Fact]
    public void R7_contacted_by_hand_from_new_counts_as_a_contact()
    {
        var quote = Open();

        Assert.True(quote.ChangeStatus(QuoteStatus.Contacted, Change(), out _).IsSuccess);

        Assert.Equal(Now, quote.LastContactAt);
        Assert.Equal(Today.AddDays(2), quote.FollowUpAt);
    }

    [Fact]
    public void R8_converting_clears_the_follow_up_and_a_closed_quote_is_no_longer_expired()
    {
        var quote = Quote.Create(
            "Q-0002", new QuoteDraft("زبون", "+965 9955 1234", null, null, null, QuoteSource.Configurator, null),
            [new QuoteLineDraft(Guid.NewGuid(), "باب", "Door", "WPVC", "plain", "white", 90, 210, 1, 64m, [])], Now, schedule: QuoteSchedule.For(Today.AddDays(-30), 14, 2)).Value;
        Assert.True(quote.IsExpired(Today));

        Assert.True(quote.Convert(Guid.NewGuid(), Now).IsSuccess);

        Assert.Null(quote.FollowUpAt);
        Assert.False(quote.IsExpired(Today));
    }

    [Fact]
    public void R9_a_reminder_counts_as_a_contact_and_stops_at_the_limit()
    {
        var quote = Open();
        var follow = quote.FollowUpAt;

        Assert.True(quote.CheckCanRemind(2).IsSuccess);
        quote.RecordReminder(Now.AddHours(2));
        Assert.True(quote.CheckCanRemind(2).IsSuccess);
        quote.RecordReminder(Now.AddHours(3));

        Assert.Equal(2, quote.RemindersSent);
        Assert.Equal(Now.AddHours(3), quote.LastContactAt);
        Assert.Equal(follow, quote.FollowUpAt);
        Assert.Equal(QuoteErrors.ReminderLimit, quote.CheckCanRemind(2).Error);
        Assert.Equal(QuoteErrors.ReminderLimit, quote.CheckCanRemind(0).Error);
    }

    [Fact]
    public void An_order_released_back_leaves_the_quote_contacted_without_a_follow_up()
    {
        var quote = Quote.Create(
            "Q-0003", new QuoteDraft("زبون", "+965 9955 1234", null, null, null, QuoteSource.Configurator, null),
            [new QuoteLineDraft(Guid.NewGuid(), "باب", "Door", "WPVC", "plain", "white", 90, 210, 1, 64m, [])], Now).Value;
        quote.Convert(Guid.NewGuid(), Now);

        quote.ReleaseOrder(Now, quote.TrackingToken);

        Assert.Equal(QuoteStatus.Contacted, quote.Status);
        Assert.Null(quote.FollowUpAt);
        Assert.True(quote.IsOpen);
    }

    [Fact]
    public void A_released_quote_takes_the_orders_current_tracking_key_so_a_regenerated_or_revoked_link_does_not_come_back()
    {
        Quote NewConverted()
        {
            var made = Quote.Create(
                "Q-0004", new QuoteDraft("زبون", "+965 9955 1234", null, null, null, QuoteSource.Configurator, null),
                [new QuoteLineDraft(Guid.NewGuid(), "باب", "Door", "WPVC", "plain", "white", 90, 210, 1, 64m, [])], Now).Value;
            made.Convert(Guid.NewGuid(), Now);
            return made;
        }

        var regenerated = NewConverted();
        var original = regenerated.TrackingToken;
        var fresh = Order.NewTrackingToken();
        regenerated.ReleaseOrder(Now, fresh);
        Assert.Equal(fresh, regenerated.TrackingToken);
        Assert.NotEqual(original, regenerated.TrackingToken);

        var revoked = NewConverted();
        revoked.ReleaseOrder(Now, null);
        Assert.Null(revoked.TrackingToken);
    }
}
