using System.Net;
using System.Net.Http.Json;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>Security hardening: the timed lock leaks nothing and expires, a wrong current password counts, nobody manages an owner.</summary>
[Collection(ApiCollection.Name)]
public sealed class AuthHardeningTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Dana = "dana@rawaq.example";

    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_timed_lock_answers_exactly_like_an_unknown_email_even_for_the_right_password()
    {
        using var client = factory.CreateBareClient();
        for (var i = 0; i < 5; i++)
        {
            await IdentityApi.LoginAsync(client, Dana, "Wrong#Pass1");
        }

        var locked = await IdentityApi.LoginAsync(client, Dana);
        var unknown = await IdentityApi.LoginAsync(client, "nobody-here@rawaq.example");

        Assert.Equal(HttpStatusCode.Unauthorized, locked.Response.StatusCode);
        Assert.Equal(unknown.Response.StatusCode, locked.Response.StatusCode);
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(locked.Response));
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(unknown.Response));
        Assert.Equal("active", await factory.ScalarAsync($"SELECT status FROM identity.users WHERE email = '{Dana}'"));
    }

    [Fact]
    public async Task A_timed_lock_expires_and_the_right_password_signs_in_again()
    {
        using var client = factory.CreateBareClient();
        for (var i = 0; i < 5; i++)
        {
            await IdentityApi.LoginAsync(client, Dana, "Wrong#Pass1");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await IdentityApi.LoginAsync(client, Dana)).Response.StatusCode);

        await factory.ExecuteAsync($"UPDATE identity.users SET locked_until = now() - interval '1 minute' WHERE email = '{Dana}'");

        var after = await IdentityApi.LoginAsync(client, Dana);
        Assert.Equal(HttpStatusCode.OK, after.Response.StatusCode);
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE email = '{Dana}' AND locked_until IS NULL AND lock_count = 0"));
    }

    [Fact]
    public async Task A_second_lock_lasts_longer_than_the_first()
    {
        using var client = factory.CreateBareClient();
        for (var i = 0; i < 5; i++)
        {
            await IdentityApi.LoginAsync(client, Dana, "Wrong#Pass1");
        }

        await factory.ExecuteAsync($"UPDATE identity.users SET locked_until = now() - interval '1 minute' WHERE email = '{Dana}'");
        for (var i = 0; i < 5; i++)
        {
            await IdentityApi.LoginAsync(client, Dana, "Wrong#Pass1");
        }

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE email = '{Dana}' AND lock_count = 2 AND locked_until > now() + interval '25 minutes'"));
    }

    [Fact]
    public async Task Wrong_current_passwords_on_change_password_count_as_failed_sign_ins_and_lock()
    {
        using var client = await factory.SignedInClientAsync("noura@rawaq.example");

        for (var i = 0; i < 5; i++)
        {
            var wrong = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "Not#Right1", newPassword = IdentityApi.StrongPassword });
            Assert.Equal("User.WrongPassword", await IdentityApi.CodeAsync(wrong));
        }

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE email = 'noura@rawaq.example' AND locked_until > now()"));
        var right = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = ApiFactory.DemoPassword, newPassword = IdentityApi.StrongPassword });
        Assert.Equal("User.WrongPassword", await IdentityApi.CodeAsync(right));

        using var bare = factory.CreateBareClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await IdentityApi.LoginAsync(bare, "noura@rawaq.example")).Response.StatusCode);
    }

    [Fact]
    public async Task A_non_owner_with_users_edit_cannot_reset_suspend_or_otherwise_manage_the_owner()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var fahadId = await IdentityApi.UserIdAsync(factory, "fahad@rawaq.example");
        await IdentityApi.SetOverrideAsync(owner, fahadId, "users.edit", "allow");
        using var fahad = await factory.SignedInClientAsync("fahad@rawaq.example");
        var ownerId = await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail);
        var etag = await IdentityApi.EtagAsync(fahad, $"/api/v1/users/{ownerId}");

        var reset = await IdentityApi.SendAsync(fahad, HttpMethod.Post, $"/api/v1/users/{ownerId}/reset-password", etag);
        var suspend = await IdentityApi.SendAsync(fahad, HttpMethod.Post, $"/api/v1/users/{ownerId}/suspend", etag, new { reason = "test" });
        var force = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{ownerId}/force-password-change", etag, new { value = true });
        var mfa = await IdentityApi.SendAsync(fahad, HttpMethod.Put, $"/api/v1/users/{ownerId}/mfa", etag, new { enabled = false });
        var revoke = await IdentityApi.SendAsync(fahad, HttpMethod.Post, $"/api/v1/users/{ownerId}/sessions/revoke-all", null);

        foreach (var response in new[] { reset, suspend, force, mfa, revoke })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("Identity.CannotManageUser", await IdentityApi.CodeAsync(response));
        }

        Assert.Equal("active", await factory.ScalarAsync($"SELECT status FROM identity.users WHERE id = '{ownerId}'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM public.audit_log WHERE action = 'password.reset'"));
    }

    [Fact]
    public async Task The_owner_can_still_reset_a_user()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var noura = await IdentityApi.UserIdAsync(factory, "noura@rawaq.example");
        var etag = await IdentityApi.EtagAsync(owner, $"/api/v1/users/{noura}");

        var reset = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/users/{noura}/reset-password", etag);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
    }
}
