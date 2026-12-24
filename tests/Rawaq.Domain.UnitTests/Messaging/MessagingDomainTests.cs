using Rawaq.Domain.Messaging;

namespace Rawaq.Domain.UnitTests.Messaging;

public sealed class MessagingDomainTests
{
    [Theory]
    [InlineData("9912 3456", "96599123456")]
    [InlineData("0096599123456", "96599123456")]
    [InlineData("+965 9912 3456", "96599123456")]
    [InlineData("12345", null)]
    [InlineData("1234567890123456", null)]
    [InlineData(null, null)]
    public void Phone_is_normalised(string? input, string? expected) => Assert.Equal(expected, PhoneNormalizer.ToDigits(input));

    [Fact]
    public void Missing_variable_renders_empty_and_values_are_trimmed()
    {
        var text = TemplateText.Render("hi {name}, {text}{x}", new Dictionary<string, string> { ["name"] = "  Ali ", ["text"] = "ok" });
        Assert.Equal("hi Ali, ok", text);
        Assert.Equal(["name", "text", "x"], TemplateText.Variables("hi {name}, {text}{x}{name}"));
    }

    [Fact]
    public void Notification_needs_an_audience_and_an_admin_link()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<ArgumentException>(() => Notification.Create("k1", "info", "t", "t", "", "", null, null, null, null, null, null, now));
        Assert.Throws<ArgumentException>(() => Notification.Create("k1", "info", "t", "t", "", "", "/x", "quotes.view", null, null, null, null, now));
        Assert.Throws<ArgumentException>(() => Notification.Create("k1", "info", "t", "t", "", "", null, "nope.view", null, null, null, null, now));
        var n = Notification.Create("k1", "info", new string('a', 300), "t", "", "", "/admin/orders", "quotes.view", null, null, null, null, now);
        Assert.Equal(120, n.TitleAr.Length);
        Assert.EndsWith("…", n.TitleAr);
        Assert.Equal(now.AddDays(30), n.ExpiresAt);
    }

    [Fact]
    public void Message_transitions_follow_R13()
    {
        var m = OutboundMessage.Queue("general", null, "A", "99123456", "96599123456", null, "ar", MessageChannel.Manual, "b", null, null, null, null, DateTimeOffset.UtcNow, null);
        Assert.True(m.Retry().IsFailure);
        Assert.True(m.MarkSent(DateTimeOffset.UtcNow, null).IsSuccess);
        Assert.True(m.MarkSent(DateTimeOffset.UtcNow, null).IsFailure);
        Assert.True(m.Cancel().IsFailure);
    }

    [Fact]
    public void Sender_fails_after_three_attempts_with_growing_wait()
    {
        var now = DateTimeOffset.UtcNow;
        var m = OutboundMessage.Queue("general", null, "A", "99123456", "96599123456", null, "ar", MessageChannel.Whatsapp, "b", null, null, null, null, now, null);
        m.RecordFailure("e", now);
        Assert.Equal(MessageStatus.Queued, m.Status);
        Assert.Equal(now.AddMinutes(1), m.NextAttemptAt);
        m.RecordFailure("e", now);
        Assert.Equal(now.AddMinutes(5), m.NextAttemptAt);
        m.RecordFailure("e", now);
        Assert.Equal(MessageStatus.Failed, m.Status);
        Assert.True(m.Retry().IsSuccess);
    }

    [Fact]
    public void A_held_email_waits_and_withdrawing_it_frees_its_key()
    {
        var now = DateTimeOffset.UtcNow;
        var m = Email("track:1:ready", now, now.AddMinutes(5));
        Assert.Equal(now.AddMinutes(5), m.NextAttemptAt);
        Assert.True(m.Withdraw().IsSuccess);
        Assert.Equal(MessageStatus.Cancelled, m.Status);
        Assert.Null(m.DedupeKey);
        Assert.Null(m.NextAttemptAt);
        Assert.True(m.Withdraw().IsFailure);
    }

    [Fact]
    public void A_person_cannot_mark_an_email_as_sent()
    {
        var now = DateTimeOffset.UtcNow;
        var m = Email(null, now, null);
        Assert.True(m.MarkSent(now, null).IsFailure);
        Assert.Equal(MessageStatus.Queued, m.Status);
    }

    private static OutboundMessage Email(string? key, DateTimeOffset now, DateTimeOffset? notBefore) =>
        OutboundMessage.Queue("general", null, "A", null, null, "a@example.com", "ar", MessageChannel.Email, "b", "s", null, null, key, now, null, notBefore);
}
