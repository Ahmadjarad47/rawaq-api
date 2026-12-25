using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>S01.1 to S01.5 and S01.21: sign-in, wrong passwords and the lock, suspended and invited accounts, the forced password change, rate limit.</summary>
[Collection(ApiCollection.Name)]
public sealed class LoginTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S01_1_the_owner_signs_in_gets_a_token_a_scoped_httponly_cookie_and_all_108_permissions()
    {
        using var client = factory.CreateBareClient();

        var login = await IdentityApi.LoginAsync(client, IdentityApi.OwnerEmail);

        Assert.Equal(HttpStatusCode.OK, login.Response.StatusCode);
        Assert.False(string.IsNullOrEmpty(login.AccessToken));
        Assert.Equal(900, login.Body.GetProperty("expiresIn").GetInt32());
        Assert.Equal(108, login.Body.GetProperty("user").GetProperty("permissions").GetArrayLength());
        Assert.True(login.Body.GetProperty("user").GetProperty("role").GetProperty("system").GetBoolean());
        Assert.False(login.Body.TryGetProperty("refreshToken", out _));

        var cookie = login.Response.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("rawaq_rt=", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("secure", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", cookie, StringComparison.Ordinal);
        Assert.Contains("path=/api/v1/auth", cookie, StringComparison.Ordinal);
        Assert.Contains("max-age=604800", cookie, StringComparison.Ordinal);
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.sessions"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.refresh_tokens"));
    }

    [Fact]
    public async Task The_refresh_cookie_is_secure_over_https_and_plain_over_http_so_a_site_without_tls_keeps_its_session()
    {
        using var https = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        var login = await IdentityApi.LoginAsync(https, IdentityApi.OwnerEmail);

        Assert.Equal(HttpStatusCode.OK, login.Response.StatusCode);
        var cookie = login.Response.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("rawaq_rt=", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("secure", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S01_1_me_returns_the_profile_the_role_the_permission_list_and_the_session()
    {
        using var client = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var me = await IdentityApi.JsonAsync(await client.GetAsync("/api/v1/auth/me"));

        Assert.Equal(IdentityApi.OwnerEmail, me.GetProperty("email").GetString());
        Assert.Equal("active", me.GetProperty("status").GetString());
        Assert.Equal("owner", me.GetProperty("role").GetProperty("code").GetString());
        Assert.Equal(108, me.GetProperty("permissions").GetArrayLength());
        Assert.False(me.GetProperty("mfaEnabled").GetBoolean());
        Assert.False(me.GetProperty("mfaMandatory").GetBoolean()); // Mfa:Enforce is off in the tests; MfaTests covers it on
        Assert.False(me.GetProperty("mustChangePassword").GetBoolean());
        Assert.NotEqual(Guid.Empty, me.GetProperty("sessionId").GetGuid());
    }

    [Fact]
    public async Task S01_1_the_session_records_the_device_and_browser_from_the_user_agent()
    {
        using var client = factory.CreateBareClient();
        const string agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/138.0.0.0 Safari/537.36";

        var login = await IdentityApi.LoginAsync(client, IdentityApi.OwnerEmail, userAgent: agent);
        var sessions = await IdentityApi.JsonAsync(await IdentityApi.WithToken(factory, login.AccessToken!).GetAsync("/api/v1/auth/sessions"));

        var mine = sessions.EnumerateArray().Single();
        Assert.Equal("Windows", mine.GetProperty("device").GetString());
        Assert.Equal("Chrome 138", mine.GetProperty("browser").GetString());
        Assert.True(mine.GetProperty("current").GetBoolean());
    }

    [Fact]
    public async Task S01_2_unknown_email_and_wrong_password_give_the_same_401_and_are_audited()
    {
        using var client = factory.CreateBareClient();

        var unknown = await IdentityApi.LoginAsync(client, "nobody@rawaq.example", "Wrong#Pass1");
        var wrong = await IdentityApi.LoginAsync(client, "dana@rawaq.example", "Wrong#Pass1");

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.Response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Response.StatusCode);
        var a = await IdentityApi.JsonAsync(unknown.Response);
        var b = await IdentityApi.JsonAsync(wrong.Response);
        Assert.Equal("Auth.InvalidCredentials", a.GetProperty("code").GetString());
        Assert.Equal(a.GetProperty("code").GetString(), b.GetProperty("code").GetString());
        Assert.Equal(a.GetProperty("detail").GetString(), b.GetProperty("detail").GetString());

        Assert.Equal(1, await factory.CountAsync(
            "SELECT count(*) FROM public.audit_log WHERE action = 'login.failed' AND category = 'security' AND actor_id IS NULL AND target = 'nobody@rawaq.example'"));
        var danaId = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM public.audit_log WHERE action = 'login.failed' AND actor_id = '{danaId}'"));
    }

    [Fact]
    public async Task S01_2_no_password_ever_reaches_the_audit_log()
    {
        using var client = factory.CreateBareClient();

        await IdentityApi.LoginAsync(client, "dana@rawaq.example", "Wrong#Pass1");
        await IdentityApi.LoginAsync(client, "dana@rawaq.example");

        Assert.Equal(0, await factory.CountAsync(
            $"SELECT count(*) FROM public.audit_log WHERE concat_ws(' ', details, target, before::text, after::text) LIKE '%Wrong#Pass1%' OR concat_ws(' ', details, target, before::text, after::text) LIKE '%{ApiFactory.DemoPassword}%'"));
        Assert.Equal(0, await factory.CountAsync(
            "SELECT count(*) FROM public.audit_log WHERE concat_ws(' ', before::text, after::text) ILIKE '%password_hash%' OR concat_ws(' ', before::text, after::text) ILIKE '%passwordHash%'"));
    }

    [Fact]
    public async Task S01_3_five_wrong_passwords_lock_the_account_for_a_while_the_answer_never_changes_and_unlock_restores_it()
    {
        using var client = factory.CreateBareClient();
        var danaId = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");

        for (var i = 1; i <= 5; i++)
        {
            var wrong = await IdentityApi.LoginAsync(client, "dana@rawaq.example", "Wrong#Pass1");
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.Response.StatusCode);
            Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(wrong.Response));
        }

        Assert.Equal("active", await factory.ScalarAsync($"SELECT status FROM identity.users WHERE id = '{danaId}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE id = '{danaId}' AND locked_until > now()"));

        // Locked: even the right password gets the generic answer (no oracle), so the lock cannot be used to confirm a guess.
        var correct = await IdentityApi.LoginAsync(client, "dana@rawaq.example");
        Assert.Equal(HttpStatusCode.Unauthorized, correct.Response.StatusCode);
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(correct.Response));

        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{danaId}");
        var unlock = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{danaId}/unlock", etag);
        Assert.Equal(HttpStatusCode.OK, unlock.StatusCode);

        var after = await IdentityApi.LoginAsync(client, "dana@rawaq.example");
        Assert.Equal(HttpStatusCode.OK, after.Response.StatusCode);
        Assert.Equal("0", await factory.ScalarAsync($"SELECT failed_logins FROM identity.users WHERE id = '{danaId}'"));
    }

    [Fact]
    public async Task S01_3_a_stranger_who_locks_an_account_does_not_lock_out_the_real_user_on_another_client()
    {
        await using var host = factory.CreateHost(configure: b => b.ConfigureServices(s => s.AddTransient<IStartupFilter, TestClientIpStartupFilter>()));
        using var client = host.CreateClient();
        var danaId = await IdentityApi.UserIdAsync(factory, "dana@rawaq.example");

        Task<HttpResponseMessage> LoginFromAsync(string ip, string password)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = JsonContent.Create(new { email = "dana@rawaq.example", password }) };
            request.Headers.TryAddWithoutValidation(TestClientIpStartupFilter.Header, ip);
            return client.SendAsync(request);
        }

        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginFromAsync("203.0.113.66", "Wrong#Pass1")).StatusCode);
        }

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE id = '{danaId}' AND locked_until > now()"));

        // The client that failed stays locked out, even with the right password.
        var attacker = await LoginFromAsync("203.0.113.66", ApiFactory.DemoPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, attacker.StatusCode);
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(attacker));

        // Another client gets a normal check: a wrong password is still refused, and then that client is held too.
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginFromAsync("198.51.100.7", "Wrong#Pass1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginFromAsync("198.51.100.7", ApiFactory.DemoPassword)).StatusCode);

        // The real user, on a client with no failures, signs in with the right password; that clears the lock.
        var owner = await LoginFromAsync("198.51.100.8", ApiFactory.DemoPassword);
        Assert.Equal(HttpStatusCode.OK, owner.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE id = '{danaId}' AND locked_until IS NOT NULL"));
    }

    [Fact]
    public async Task S01_3_the_seeded_locked_user_hears_that_it_is_locked_only_after_the_right_password()
    {
        using var client = factory.CreateBareClient();

        var guess = await IdentityApi.LoginAsync(client, "turki@rawaq.example", "Wrong#Pass1");
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(guess.Response));

        var locked = await IdentityApi.LoginAsync(client, "turki@rawaq.example");

        Assert.Equal(HttpStatusCode.Forbidden, locked.Response.StatusCode);
        Assert.Equal("Auth.AccountLocked", await IdentityApi.CodeAsync(locked.Response));
    }

    [Fact]
    public async Task S01_4_a_suspended_user_is_refused_and_an_invited_user_becomes_active_with_a_forced_password_change()
    {
        using var client = factory.CreateBareClient();

        var guess = await IdentityApi.LoginAsync(client, "hamad@rawaq.example", "Wrong#Pass1");
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(guess.Response));

        var suspended = await IdentityApi.LoginAsync(client, "hamad@rawaq.example");
        Assert.Equal(HttpStatusCode.Forbidden, suspended.Response.StatusCode);
        Assert.Equal("Auth.AccountSuspended", await IdentityApi.CodeAsync(suspended.Response));

        var invited = await IdentityApi.LoginAsync(client, "lulwa@rawaq.example");
        Assert.Equal(HttpStatusCode.OK, invited.Response.StatusCode);
        Assert.Equal("active", invited.Body.GetProperty("user").GetProperty("status").GetString());
        Assert.True(invited.Body.GetProperty("user").GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal("active", await factory.ScalarAsync("SELECT status FROM identity.users WHERE email = 'lulwa@rawaq.example'"));
        Assert.False(string.IsNullOrEmpty(await factory.ScalarAsync("SELECT last_login_at::text FROM identity.users WHERE email = 'lulwa@rawaq.example'")));
    }

    [Fact]
    public async Task S01_5_a_forced_password_change_blocks_every_route_until_a_strong_password_is_set()
    {
        using var client = await factory.SignedInClientAsync("lulwa@rawaq.example");

        var blocked = await client.GetAsync("/api/v1/users");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("Auth.PasswordChangeRequired", await IdentityApi.CodeAsync(blocked));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/sessions")).StatusCode);

        var weak = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = ApiFactory.DemoPassword, newPassword = "abc" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        var problem = await IdentityApi.JsonAsync(weak);
        Assert.Equal("User.WeakPassword", problem.GetProperty("code").GetString());
        Assert.Equal(["length", "upper", "digit", "symbol"], problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!).ToArray());

        var strong = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = ApiFactory.DemoPassword, newPassword = IdentityApi.StrongPassword });
        Assert.Equal(HttpStatusCode.NoContent, strong.StatusCode);

        // The accountant has no users.view: from here the normal permission check answers, not the password gate.
        var after = await client.GetAsync("/api/v1/users");
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(after));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'password.change'"));
    }

    [Fact]
    public async Task S01_5_the_current_password_must_be_right_and_the_new_one_different()
    {
        using var client = await factory.SignedInClientAsync("lulwa@rawaq.example");

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "Not#Right1", newPassword = IdentityApi.StrongPassword });
        var same = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = ApiFactory.DemoPassword, newPassword = ApiFactory.DemoPassword });

        Assert.Equal("User.WrongPassword", await IdentityApi.CodeAsync(wrong));
        Assert.Equal("User.PasswordReused", await IdentityApi.CodeAsync(same));
    }

    [Fact]
    public async Task S01_5_changing_the_password_ends_the_other_sessions_but_not_the_current_one()
    {
        using var first = await factory.SignedInClientAsync("noura@rawaq.example");
        using var second = await factory.SignedInClientAsync("noura@rawaq.example");

        var change = await second.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = ApiFactory.DemoPassword, newPassword = IdentityApi.StrongPassword });

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/api/v1/auth/me")).StatusCode);
        var relogin = await IdentityApi.LoginAsync(factory.CreateBareClient(), "noura@rawaq.example", IdentityApi.StrongPassword);
        Assert.Equal(HttpStatusCode.OK, relogin.Response.StatusCode);
    }

    [Fact]
    public async Task S01_21_the_eleventh_sign_in_attempt_in_a_minute_from_one_address_is_429()
    {
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:Login:PermitLimit", "10"));
        using var client = limited.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@rawaq.example", password = "Wrong#Pass1" })).StatusCode);
        }

        var eleventh = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@rawaq.example", password = "Wrong#Pass1" });

        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
        Assert.True(eleventh.Headers.Contains("Retry-After"));
        Assert.Equal("RateLimit.Exceeded", (await eleventh.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task S01_21_change_password_shares_the_login_limit()
    {
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:Login:PermitLimit", "3"));
        using var client = limited.CreateClient();
        var login = await IdentityApi.LoginAsync(client, "dana@rawaq.example");
        using var signedIn = IdentityApi.WithToken(factory, login.AccessToken!, limited);

        var results = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            results.Add((await signedIn.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "Not#Right1", newPassword = IdentityApi.StrongPassword })).StatusCode);
        }

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.TooManyRequests], results);
    }
}
