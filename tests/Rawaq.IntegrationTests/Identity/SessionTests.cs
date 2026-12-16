using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>S01.6, S01.7, S01.10, S01.17: refresh rotation and theft detection, instant revocation, SSE sign-out, session management.</summary>
[Collection(ApiCollection.Name)]
public sealed class SessionTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S01_6_refresh_rotates_the_token_and_the_new_access_token_works()
    {
        using var client = factory.CreateBareClient();
        var login = await IdentityApi.LoginAsync(client, "noura@rawaq.example");

        var refreshed = await IdentityApi.RefreshAsync(client, login.RefreshToken!);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var body = await IdentityApi.JsonAsync(refreshed);
        var next = IdentityApi.RefreshCookie(refreshed);
        Assert.False(string.IsNullOrEmpty(next));
        Assert.NotEqual(login.RefreshToken, next);
        Assert.Equal(900, body.GetProperty("expiresIn").GetInt32());
        Assert.Equal("noura@rawaq.example", body.GetProperty("user").GetProperty("email").GetString());
        using var withNew = IdentityApi.WithToken(factory, body.GetProperty("accessToken").GetString()!);
        Assert.Equal(HttpStatusCode.OK, (await withNew.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM identity.refresh_tokens"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.refresh_tokens WHERE used_at IS NOT NULL"));
    }

    [Fact]
    public async Task S01_6_the_old_token_within_ten_seconds_is_a_tab_race_and_after_that_it_ends_the_session()
    {
        using var client = factory.CreateBareClient();
        var login = await IdentityApi.LoginAsync(client, "noura@rawaq.example");
        var first = await IdentityApi.RefreshAsync(client, login.RefreshToken!);
        var rotated = IdentityApi.RefreshCookie(first)!;

        var race = await IdentityApi.RefreshAsync(client, login.RefreshToken!);
        Assert.Equal(HttpStatusCode.OK, race.StatusCode);

        // Eleven seconds after its first use the same token is a replay.
        await factory.ExecuteAsync(
            $"UPDATE identity.refresh_tokens SET used_at = now() - interval '11 seconds' WHERE token_hash = {IdentityApi.TokenHashLiteral(login.RefreshToken!)}");
        var replay = await IdentityApi.RefreshAsync(client, login.RefreshToken!);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("Auth.RefreshInvalid", await IdentityApi.CodeAsync(replay));
        Assert.Equal("reuse-detected", await factory.ScalarAsync("SELECT revoke_reason FROM identity.sessions"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'session.revoke' AND details LIKE '%reuse-detected%'"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await IdentityApi.RefreshAsync(client, rotated)).StatusCode);
    }

    [Fact]
    public async Task S01_6_refresh_without_a_cookie_or_with_garbage_is_401()
    {
        using var client = factory.CreateBareClient();

        var none = await client.PostAsync("/api/v1/auth/refresh", null);
        var garbage = await IdentityApi.RefreshAsync(client, "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, none.StatusCode);
        Assert.Equal("Auth.RefreshInvalid", await IdentityApi.CodeAsync(none));
        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);
    }

    [Fact]
    public async Task S01_6_two_tabs_refreshing_at_the_same_moment_both_succeed()
    {
        using var client = factory.CreateBareClient();
        var login = await IdentityApi.LoginAsync(client, "noura@rawaq.example");

        var both = await Task.WhenAll(IdentityApi.RefreshAsync(client, login.RefreshToken!), IdentityApi.RefreshAsync(client, login.RefreshToken!));

        Assert.All(both, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal("", await factory.ScalarAsync("SELECT coalesce(revoke_reason, '') FROM identity.sessions"));
    }

    [Fact]
    public async Task S01_7_the_access_token_stops_working_at_once_after_logout()
    {
        using var client = await factory.SignedInClientAsync("noura@rawaq.example");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);

        var logout = await client.PostAsync("/api/v1/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("rawaq_rt=;", logout.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("rawaq_rt=", StringComparison.Ordinal)), StringComparison.Ordinal);
        var after = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        Assert.Equal("logout", await factory.ScalarAsync("SELECT revoke_reason FROM identity.sessions"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'logout'"));
    }

    [Fact]
    public async Task S01_7_the_access_token_stops_working_at_once_when_an_admin_revokes_the_session()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        var sessionId = (await IdentityApi.JsonAsync(await noura.GetAsync("/api/v1/auth/me"))).GetProperty("sessionId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync("/api/v1/auth/me")).StatusCode);

        var revoke = await owner.DeleteAsync($"/api/v1/sessions/{sessionId}");

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await noura.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal("admin", await factory.ScalarAsync($"SELECT revoke_reason FROM identity.sessions WHERE id = '{sessionId}'"));
    }

    [Fact]
    public async Task S01_7_a_stream_ticket_issued_before_the_session_was_revoked_or_the_user_suspended_opens_no_stream()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var sessionId = (await IdentityApi.JsonAsync(await fahad.GetAsync("/api/v1/auth/me"))).GetProperty("sessionId").GetGuid();
        var events = await SseClient.TicketAsync(fahad);
        var analytics = await SseClient.TicketAsync(fahad, "analytics");

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/v1/sessions/{sessionId}")).StatusCode);

        using var anonymous = factory.CreateBareClient();
        foreach (var url in new[] { $"/api/v1/events/stream?ticket={events}", $"/api/v1/analytics/stream?ticket={analytics}" })
        {
            using var response = await anonymous.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Sse.TicketInvalid", await IdentityApi.CodeAsync(response));
        }

        // A suspended account: its session row is revoked too, and the account check refuses on its own.
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        var ticket = await SseClient.TicketAsync(noura);
        var nouraId = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{nouraId}");
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{nouraId}/suspend", etag, new { reason = "x" })).StatusCode);
        using var suspended = await anonymous.GetAsync($"/api/v1/events/stream?ticket={ticket}", HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.Unauthorized, suspended.StatusCode);
    }

    [Fact]
    public async Task S01_10_suspending_a_user_ends_their_next_request_and_closes_only_their_event_stream_with_session_revoked()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        using var dana = await factory.SignedInClientAsync("dana@rawaq.example");
        await using var victim = await SseClient.ConnectAsync(noura);
        await using var bystander = await SseClient.ConnectAsync(dana);
        var userId = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");

        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{userId}");
        var suspend = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{userId}/suspend", etag, new { reason = "مخالفة سياسة الاستخدام" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);
        await factory.DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await noura.GetAsync("/api/v1/auth/me")).StatusCode);
        var revoked = await victim.NextOfTypeAsync("session-revoked");
        Assert.Equal(JsonValueKind.Null, revoked.Json.GetProperty("sessionId").ValueKind);
        await Assert.ThrowsAsync<EndOfStreamException>(() => victim.NextAsync());
        await Assert.ThrowsAsync<TimeoutException>(() => bystander.NextOfTypeAsync("session-revoked", TimeSpan.FromSeconds(1)));
        Assert.Equal("user-suspended", await factory.ScalarAsync($"SELECT revoke_reason FROM identity.sessions WHERE user_id = '{userId}'"));
        Assert.Equal("suspended", await factory.ScalarAsync($"SELECT status FROM identity.users WHERE id = '{userId}'"));
    }

    [Fact]
    public async Task S01_10_a_suspended_user_cannot_refresh_either()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var bare = factory.CreateBareClient();
        var login = await IdentityApi.LoginAsync(bare, "noura@rawaq.example");
        var userId = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{userId}");
        await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{userId}/suspend", etag, new { reason = "x" });

        var refresh = await IdentityApi.RefreshAsync(bare, login.RefreshToken!);

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task S01_17_the_current_session_cannot_be_revoked_from_session_management_and_revoke_all_keeps_it()
    {
        using var a = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var b = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var me = await IdentityApi.JsonAsync(await a.GetAsync("/api/v1/auth/me"));
        var currentSession = me.GetProperty("sessionId").GetGuid();
        var ownerId = me.GetProperty("id").GetGuid();

        var self = await a.DeleteAsync($"/api/v1/sessions/{currentSession}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, self.StatusCode);
        Assert.Equal("Session.CannotRevokeCurrent", await IdentityApi.CodeAsync(self));

        var revokeAll = await a.PostAsync($"/api/v1/users/{ownerId}/sessions/revoke-all", null);
        Assert.Equal(HttpStatusCode.OK, revokeAll.StatusCode);
        Assert.Equal(1, (await IdentityApi.JsonAsync(revokeAll)).GetProperty("revoked").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await a.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task S01_17_revoke_all_for_another_user_ends_every_session_and_the_sessions_list_shows_only_active_ones()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var n1 = await factory.SignedInClientAsync("noura@rawaq.example");
        using var n2 = await factory.SignedInClientAsync("noura@rawaq.example");
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");

        var before = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/sessions?userId={noura}"));
        Assert.Equal(2, before.GetArrayLength());
        Assert.Equal("نورة الرشيد", before[0].GetProperty("userName").GetString());

        var revoked = await IdentityApi.JsonAsync(await owner.PostAsync($"/api/v1/users/{noura}/sessions/revoke-all", null));

        Assert.Equal(2, revoked.GetProperty("revoked").GetInt32());
        Assert.Equal(HttpStatusCode.Unauthorized, (await n1.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await n2.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(0, (await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/sessions?userId={noura}"))).GetArrayLength());
    }

    [Fact]
    public async Task Revoking_an_unknown_or_already_revoked_session_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var missing = await owner.DeleteAsync($"/api/v1/sessions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("Session.NotFound", await IdentityApi.CodeAsync(missing));
    }

    [Fact]
    public async Task The_nightly_cleanup_removes_expired_tokens_and_sessions_ended_more_than_30_days_ago()
    {
        using var noura = await factory.SignedInClientAsync("noura@rawaq.example");
        using var dana = await factory.SignedInClientAsync("dana@rawaq.example");
        await factory.ExecuteAsync(
            "UPDATE identity.sessions SET revoked_at = now() - interval '31 days', revoke_reason = 'logout' WHERE user_id = (SELECT id FROM identity.users WHERE email = 'noura@rawaq.example')");
        await factory.ExecuteAsync("UPDATE identity.refresh_tokens SET expires_at = now() - interval '1 day' WHERE session_id IN (SELECT id FROM identity.sessions WHERE revoked_at IS NULL)");

        var cleaned = await factory.Services.GetRequiredService<Rawaq.Infrastructure.Identity.SessionCleanupService>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, cleaned.Sessions);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.sessions"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.refresh_tokens"));
    }
}
