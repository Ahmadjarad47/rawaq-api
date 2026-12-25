using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>R23: linking an authenticator app, the second step of the sign-in, the recovery codes, and the accounts that must have it.</summary>
[Collection(ApiCollection.Name)]
public sealed class MfaTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Noura = "noura@rawaq.example";
    private const string Fahad = "fahad@rawaq.example";

    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private WebApplicationFactory<Program> EnforcingHost() => factory.CreateHost(configure: b => b.UseSetting("Mfa:Enforce", "true"));

    private static byte[] FromBase32(string text)
    {
        var bits = string.Concat(text.Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c, StringComparison.Ordinal), 2).PadLeft(5, '0')));
        return [.. Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2))];
    }

    private static string Code(byte[] secret) => Totp.CodeAt(secret, Totp.StepAt(DateTimeOffset.UtcNow));

    private static string WrongCode(byte[] secret)
    {
        var now = Totp.StepAt(DateTimeOffset.UtcNow);
        var near = Enumerable.Range(-2, 6).Select(i => Totp.CodeAt(secret, now + i)).ToHashSet();
        return Enumerable.Range(0, 10).Select(i => new string((char)('0' + i), 6)).First(c => !near.Contains(c));
    }

    /// <summary>A code works once; the tests need several within the same half minute.</summary>
    private Task ForgetUsedStepAsync() => factory.ExecuteAsync("UPDATE identity.users SET mfa_last_step = 0");

    private async Task<(byte[] Secret, List<string> Recovery)> LinkAsync(HttpClient client, string? code = null)
    {
        var setup = await client.PostAsJsonAsync("/api/v1/auth/mfa/setup", new { password = ApiFactory.DemoPassword, code });
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        var body = await IdentityApi.JsonAsync(setup);
        Assert.StartsWith("<svg", body.GetProperty("qrSvg").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("otpauth://totp/Rawaq:", body.GetProperty("otpauthUri").GetString(), StringComparison.Ordinal);
        var secret = FromBase32(body.GetProperty("secret").GetString()!);

        var confirm = await client.PostAsJsonAsync("/api/v1/auth/mfa/confirm", new { code = Code(secret) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var recovery = (await IdentityApi.JsonAsync(confirm)).GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!).ToList();
        Assert.Equal(10, recovery.Count);
        await ForgetUsedStepAsync();
        return (secret, recovery);
    }

    [Fact]
    public async Task Once_linked_the_password_alone_does_not_sign_in_and_a_code_works_once()
    {
        using var noura = await factory.SignedInClientAsync(Noura);
        var (secret, _) = await LinkAsync(noura);
        using var client = factory.CreateBareClient();

        var passwordOnly = await IdentityApi.LoginAsync(client, Noura);
        Assert.Equal(HttpStatusCode.Unauthorized, passwordOnly.Response.StatusCode);
        Assert.Equal("Auth.MfaRequired", await IdentityApi.CodeAsync(passwordOnly.Response));
        Assert.Null(IdentityApi.RefreshCookie(passwordOnly.Response));

        var wrongPassword = await IdentityApi.LoginAsync(client, Noura, "Wrong#Pass1", code: Code(secret));
        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync(wrongPassword.Response));

        var code = Code(secret);
        var signedIn = await IdentityApi.LoginAsync(client, Noura, code: code);
        Assert.Equal(HttpStatusCode.OK, signedIn.Response.StatusCode);
        Assert.True(signedIn.Body.GetProperty("user").GetProperty("mfaEnabled").GetBoolean());

        var replayed = await IdentityApi.LoginAsync(client, Noura, code: code);
        Assert.Equal("Auth.MfaInvalid", await IdentityApi.CodeAsync(replayed.Response));
    }

    [Fact]
    public async Task Five_wrong_codes_lock_the_account_like_wrong_passwords()
    {
        using var noura = await factory.SignedInClientAsync(Noura);
        var (secret, _) = await LinkAsync(noura);
        using var client = factory.CreateBareClient();

        for (var i = 0; i < 5; i++)
        {
            // asking for the code again (no code) in between must not clear the count
            Assert.Equal("Auth.MfaRequired", await IdentityApi.CodeAsync((await IdentityApi.LoginAsync(client, Noura)).Response));
            Assert.Equal("Auth.MfaInvalid", await IdentityApi.CodeAsync((await IdentityApi.LoginAsync(client, Noura, code: WrongCode(secret))).Response));
        }

        Assert.Equal("Auth.InvalidCredentials", await IdentityApi.CodeAsync((await IdentityApi.LoginAsync(client, Noura, code: Code(secret))).Response));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE email = '{Noura}' AND locked_until > now()"));
    }

    [Fact]
    public async Task A_recovery_code_signs_in_once_and_new_ones_replace_the_old()
    {
        using var noura = await factory.SignedInClientAsync(Noura);
        var (secret, recovery) = await LinkAsync(noura);
        using var client = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.LoginAsync(client, Noura, code: recovery[0].ToLowerInvariant())).Response.StatusCode);
        Assert.Equal("Auth.MfaInvalid", await IdentityApi.CodeAsync((await IdentityApi.LoginAsync(client, Noura, code: recovery[0])).Response));

        var renewed = await noura.PostAsJsonAsync("/api/v1/auth/mfa/recovery-codes", new { password = ApiFactory.DemoPassword, code = Code(secret) });
        var fresh = (await IdentityApi.JsonAsync(renewed)).GetProperty("recoveryCodes")[0].GetString()!;
        Assert.Equal("Auth.MfaInvalid", await IdentityApi.CodeAsync((await IdentityApi.LoginAsync(client, Noura, code: recovery[1])).Response));
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.LoginAsync(client, Noura, code: fresh)).Response.StatusCode);
    }

    [Fact]
    public async Task Linking_needs_the_password_and_a_right_first_code_and_ends_the_other_sessions()
    {
        using var other = await factory.SignedInClientAsync(Noura);
        using var noura = await factory.SignedInClientAsync(Noura);

        Assert.Equal("Auth.MfaNotStarted", await IdentityApi.CodeAsync(await noura.PostAsJsonAsync("/api/v1/auth/mfa/confirm", new { code = "123456" })));
        Assert.Equal("User.WrongPassword", await IdentityApi.CodeAsync(await noura.PostAsJsonAsync("/api/v1/auth/mfa/setup", new { password = "Wrong#Pass1" })));
        Assert.Equal(1, await factory.CountAsync($"SELECT failed_logins FROM identity.users WHERE email = '{Noura}'"));

        var setup = await IdentityApi.JsonAsync(await noura.PostAsJsonAsync("/api/v1/auth/mfa/setup", new { password = ApiFactory.DemoPassword }));
        var pending = FromBase32(setup.GetProperty("secret").GetString()!);
        Assert.Equal("Auth.MfaCodeWrong", await IdentityApi.CodeAsync(await noura.PostAsJsonAsync("/api/v1/auth/mfa/confirm", new { code = WrongCode(pending) })));
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.LoginAsync(factory.CreateBareClient(), Noura)).Response.StatusCode); // not on yet

        await LinkAsync(noura);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task A_linked_account_moves_to_a_new_phone_only_with_a_code_of_the_old_one()
    {
        using var noura = await factory.SignedInClientAsync(Noura);
        var (old, _) = await LinkAsync(noura);

        var withoutCode = await noura.PostAsJsonAsync("/api/v1/auth/mfa/setup", new { password = ApiFactory.DemoPassword });
        Assert.Equal(HttpStatusCode.BadRequest, withoutCode.StatusCode);
        Assert.Equal("Auth.MfaCodeWrong", await IdentityApi.CodeAsync(withoutCode));

        var (next, _) = await LinkAsync(noura, Code(old));
        using var client = factory.CreateBareClient();
        Assert.Equal("Auth.MfaInvalid", await IdentityApi.CodeAsync((await IdentityApi.LoginAsync(client, Noura, code: Code(old))).Response));
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.LoginAsync(client, Noura, code: Code(next))).Response.StatusCode);
    }

    [Fact]
    public async Task Where_it_is_enforced_an_owner_and_a_manager_reach_nothing_until_they_link_an_app()
    {
        await using var host = EnforcingHost();
        foreach (var email in new[] { IdentityApi.OwnerEmail, Fahad })
        {
            using var client = await factory.SignedInClientAsync(email, host: host);
            var blocked = await client.GetAsync("/api/v1/users");
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
            Assert.Equal("Auth.MfaSetupRequired", await IdentityApi.CodeAsync(blocked));
            var me = await IdentityApi.JsonAsync(await client.GetAsync("/api/v1/auth/me"));
            Assert.True(me.GetProperty("mfaMandatory").GetBoolean());

            var (secret, _) = await LinkAsync(client);
            await factory.DrainOutboxAsync(host);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/users")).StatusCode);

            var off = await client.PostAsJsonAsync("/api/v1/auth/mfa/disable", new { password = ApiFactory.DemoPassword, code = Code(secret) });
            Assert.Equal("Auth.MfaMandatory", await IdentityApi.CodeAsync(off));
        }

        // somebody else is not held, and may switch theirs off
        using var noura = await factory.SignedInClientAsync(Noura, host: host);
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync("/api/v1/orders")).StatusCode);
        var (nouraSecret, _) = await LinkAsync(noura);
        var disabled = await noura.PostAsJsonAsync("/api/v1/auth/mfa/disable", new { password = ApiFactory.DemoPassword, code = Code(nouraSecret) });
        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await IdentityApi.LoginAsync(factory.CreateBareClient(host), Noura)).Response.StatusCode);
    }

    [Fact]
    public async Task An_administrator_requires_it_and_resets_a_lost_phone_but_not_their_own()
    {
        await using var host = EnforcingHost();
        using var noura = await factory.SignedInClientAsync(Noura, host: host);
        await LinkAsync(noura);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail); // the shared host does not hold the owner
        var url = $"/api/v1/users/{await IdentityApi.UserIdAsync(factory, Noura)}";

        var reset = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{url}/mfa", await IdentityApi.EtagAsync(owner, url), new { enabled = false });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.False((await IdentityApi.JsonAsync(reset)).GetProperty("mfaEnabled").GetBoolean());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM identity.users WHERE email = '{Noura}' AND mfa_secret IS NULL AND cardinality(mfa_recovery_hashes) = 0"));

        await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{url}/mfa", await IdentityApi.EtagAsync(owner, url), new { enabled = true });
        using var again = await factory.SignedInClientAsync(Noura, host: host);
        Assert.Equal("Auth.MfaSetupRequired", await IdentityApi.CodeAsync(await again.GetAsync("/api/v1/orders")));

        var self = $"/api/v1/users/{await IdentityApi.UserIdAsync(factory, IdentityApi.OwnerEmail)}";
        var own = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{self}/mfa", await IdentityApi.EtagAsync(owner, self), new { enabled = false });
        Assert.Equal("Auth.MfaOwnReset", await IdentityApi.CodeAsync(own));
    }

    [Fact]
    public async Task The_secret_is_encrypted_and_never_reaches_the_audit_log_or_the_user_answers()
    {
        using var noura = await factory.SignedInClientAsync(Noura);
        var (secret, recovery) = await LinkAsync(noura);
        var id = await IdentityApi.UserIdAsync(factory, Noura);
        var stored = Convert.FromHexString(await factory.ScalarAsync($"SELECT encode(mfa_secret, 'hex') FROM identity.users WHERE id = '{id}'"));

        Assert.True(stored.AsSpan().IndexOf(secret) < 0);
        var protector = factory.Services.GetRequiredService<IMfaSecretProtector>();
        Assert.Equal(secret, protector.Unprotect(id, stored));
        Assert.Null(protector.Unprotect(Guid.NewGuid(), stored)); // copied to another user it does not open

        var audit = await factory.ScalarAsync("SELECT string_agg(a::text, ' ') FROM public.audit_log a");
        Assert.DoesNotContain("mfa_secret", audit, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("MfaSecret", audit, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RecoveryHashes", audit, StringComparison.OrdinalIgnoreCase);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var detail = await (await owner.GetAsync($"/api/v1/users/{id}")).Content.ReadAsStringAsync();
        Assert.DoesNotMatch(new Regex("secret|recovery", RegexOptions.IgnoreCase), detail);
        Assert.DoesNotContain(recovery[0], detail, StringComparison.Ordinal);
    }
}
