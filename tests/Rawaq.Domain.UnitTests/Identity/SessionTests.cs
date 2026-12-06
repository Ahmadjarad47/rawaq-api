using Rawaq.Domain.Identity;

namespace Rawaq.Domain.UnitTests.Identity;

/// <summary>Sessions and the rotating refresh token (R21).</summary>
public sealed class SessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private static Session Start() => Session.Start(Guid.NewGuid(), "Windows", "Chrome 138", "ua", null, Now);

    [Fact]
    public void A_session_is_active_for_seven_days_and_a_rotation_slides_the_expiry()
    {
        var session = Start();

        Assert.True(session.IsActive(Now));
        Assert.True(session.IsActive(Now.AddDays(6)));
        Assert.False(session.IsActive(Now.AddDays(7)));

        session.Rotate(Now.AddDays(6));

        Assert.Equal(Now.AddDays(13), session.ExpiresAt);
        Assert.Equal(Now.AddDays(6), session.LastSeenAt);
    }

    [Fact]
    public void Revoking_ends_the_session_once_and_keeps_the_first_reason()
    {
        var session = Start();
        var admin = Guid.NewGuid();

        Assert.True(session.Revoke(SessionRevokeReason.Admin, admin, Now));
        Assert.False(session.Revoke(SessionRevokeReason.Logout, null, Now.AddMinutes(1)));

        Assert.False(session.IsActive(Now));
        Assert.Equal(SessionRevokeReason.Admin, session.RevokeReason);
        Assert.Equal(admin, session.RevokedBy);
    }

    [Fact]
    public void R21_a_used_token_within_ten_seconds_is_a_tab_race_and_later_is_a_replay()
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), [1, 2, 3], Now);

        Assert.False(token.IsTabRace(Now));
        Assert.True(token.MarkUsed(Now));
        Assert.False(token.MarkUsed(Now.AddSeconds(1)));

        Assert.True(token.IsTabRace(Now.AddSeconds(10)));
        Assert.False(token.IsTabRace(Now.AddSeconds(11)));
    }

    [Fact]
    public void A_refresh_token_expires_after_seven_days()
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), [1], Now);

        Assert.False(token.IsExpired(Now.AddDays(6)));
        Assert.True(token.IsExpired(Now.AddDays(7)));
    }

    [Theory]
    [InlineData("a@b.co", true)]
    [InlineData("  a@b.co ", true)]
    [InlineData("a@b", false)]
    [InlineData("a b@c.com", false)]
    [InlineData("@c.com", false)]
    [InlineData("", false)]
    public void R3_the_email_shape_matches_the_front_end_regex(string email, bool valid) => Assert.Equal(valid, EmailRules.IsValid(email));
}
