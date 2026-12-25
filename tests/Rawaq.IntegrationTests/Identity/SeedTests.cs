using Microsoft.AspNetCore.Hosting;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>Spec 01 section 9: the always-on roles and owner, the demo users, idempotence, and the production guards.</summary>
[Collection(ApiCollection.Name)]
public sealed class SeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetIdentityAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("owner", 108)]
    [InlineData("manager", 103)]
    [InlineData("sales", 19)]
    [InlineData("factory", 22)]
    [InlineData("accountant", 23)]
    [InlineData("installer", 7)]
    [InlineData("viewer", 16)]
    [InlineData("technician", 4)]
    public async Task The_seeded_roles_have_exactly_their_permissions(string code, int count)
    {
        Assert.Equal(count, await factory.CountAsync(
            $"SELECT count(*) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = '{code}'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.roles WHERE is_system"));
    }

    [Fact]
    public async Task The_role_specifics_match_the_front_end_seed()
    {
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = 'manager' AND p.perm = 'users.view'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = 'manager' AND p.perm LIKE 'users.%' AND p.perm <> 'users.view'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = 'viewer' AND p.perm LIKE 'accounting.%'"));
        Assert.Equal("مالك النظام", await factory.ScalarAsync("SELECT name FROM identity.roles WHERE code = 'owner'"));
        Assert.Equal("#1C1C1A", await factory.ScalarAsync("SELECT color FROM identity.roles WHERE code = 'owner'"));
        Assert.Equal("Sales", await factory.ScalarAsync("SELECT name_en FROM identity.roles WHERE code = 'sales'"));
    }

    [Fact]
    public async Task The_twelve_demo_users_have_the_documented_states_exceptions_and_flags()
    {
        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM identity.users"));
        Assert.Equal("locked", await factory.ScalarAsync("SELECT status FROM identity.users WHERE email = 'turki@rawaq.example'"));
        Assert.Equal("0", await factory.ScalarAsync("SELECT failed_logins FROM identity.users WHERE email = 'turki@rawaq.example'"));
        Assert.Equal("suspended", await factory.ScalarAsync("SELECT status FROM identity.users WHERE email = 'hamad@rawaq.example'"));
        Assert.Equal("إيقاف مؤقت بانتظار تجديد الإقامة", await factory.ScalarAsync("SELECT status_reason FROM identity.users WHERE email = 'hamad@rawaq.example'"));
        Assert.Equal("invited", await factory.ScalarAsync("SELECT status FROM identity.users WHERE email = 'lulwa@rawaq.example'"));
        Assert.Equal("True", await factory.ScalarAsync("SELECT must_change_password FROM identity.users WHERE email = 'lulwa@rawaq.example'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE must_change_password"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE mfa_required AND email IN ('owner@rawaq.example', 'fahad@rawaq.example', 'mariam@rawaq.example')"));
        Assert.Equal(3, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE mfa_required"));
        Assert.Equal("True", await factory.ScalarAsync("SELECT o.allow FROM identity.user_permission_overrides o JOIN identity.users u ON u.id = o.user_id WHERE u.email = 'yousef@rawaq.example' AND o.perm = 'orders.delete'"));
        Assert.Equal("False", await factory.ScalarAsync("SELECT o.allow FROM identity.user_permission_overrides o JOIN identity.users u ON u.id = o.user_id WHERE u.email = 'salem@rawaq.example' AND o.perm = 'stock.delete'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.sessions"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE email NOT LIKE '%@rawaq.example'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE created_at < now() - interval '400 days'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.users WHERE last_login_at > now() + interval '1 hour'"));
    }

    [Fact]
    public async Task Seeding_again_changes_nothing_and_keeps_edits_made_after_the_first_seed()
    {
        await factory.ExecuteAsync("UPDATE identity.roles SET name = 'اسم معدّل' WHERE code = 'sales'");
        await factory.ExecuteAsync("UPDATE identity.users SET name = 'اسم آخر' WHERE email = 'dana@rawaq.example'");
        await factory.ExecuteAsync("DELETE FROM identity.role_permissions WHERE perm = 'quotes.view' AND role_id = (SELECT id FROM identity.roles WHERE code = 'sales')");

        await factory.Services.SeedIdentityAsync();
        await factory.Services.SeedIdentityAsync();

        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM identity.users"));
        Assert.Equal(Rawaq.Infrastructure.Seeding.SeedRoleCatalog.Roles.Count, await factory.CountAsync("SELECT count(*) FROM identity.roles"));
        Assert.Equal("اسم معدّل", await factory.ScalarAsync("SELECT name FROM identity.roles WHERE code = 'sales'"));
        Assert.Equal("اسم آخر", await factory.ScalarAsync("SELECT name FROM identity.users WHERE email = 'dana@rawaq.example'"));
        Assert.Equal(18, await factory.CountAsync("SELECT count(*) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = 'sales'"));
    }

    [Fact]
    public async Task A_new_module_permission_is_added_to_the_system_role_on_the_next_seed()
    {
        await factory.ExecuteAsync("DELETE FROM identity.role_permissions WHERE perm = 'setup.export' AND role_id = (SELECT id FROM identity.roles WHERE code = 'owner')");

        await factory.Services.SeedIdentityAsync();

        Assert.Equal(108, await factory.CountAsync("SELECT count(*) FROM identity.role_permissions p JOIN identity.roles r ON r.id = p.role_id WHERE r.code = 'owner'"));
    }

    [Fact]
    public async Task The_demo_password_comes_from_configuration_and_nothing_else_signs_in()
    {
        using var client = factory.CreateBareClient();

        var good = await IdentityApi.LoginAsync(client, "dana@rawaq.example", ApiFactory.DemoPassword);
        var front = await IdentityApi.LoginAsync(client, "fahad@rawaq.example", "rawaq123");

        Assert.True(good.Response.IsSuccessStatusCode);
        Assert.False(front.Response.IsSuccessStatusCode);
        Assert.Empty(Rawaq.Domain.Identity.PasswordPolicy.FailedRules(ApiFactory.DemoPassword));
    }

    [Fact]
    public async Task Production_refuses_demo_users_and_refuses_to_start_without_an_owner()
    {
        await using var production = factory.CreateHost(configure: b =>
        {
            b.UseSetting("Seed:Demo", "false");
            b.UseSetting("Seed:Owner:Email", string.Empty);
            b.UseSetting("Seed:Owner:Password", string.Empty);
            b.UseEnvironment("Production");
        });
        await using var demoInProduction = factory.CreateHost(configure: b => b.UseEnvironment("Production"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => demoInProduction.Services.SeedIdentityAsync());

        // No owner and nothing configured: refuse with a clear message (the demo users are the owners here, so remove them first).
        await factory.ExecuteAsync("TRUNCATE identity.refresh_tokens, identity.sessions, identity.user_permission_overrides, identity.users CASCADE");
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => production.Services.SeedIdentityAsync());
        Assert.Contains("Seed:Owner:Email", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_configured_owner_is_created_once_when_there_is_none_and_must_meet_the_password_policy()
    {
        await factory.ExecuteAsync("TRUNCATE identity.refresh_tokens, identity.sessions, identity.user_permission_overrides, identity.users CASCADE");
        await using var weak = factory.CreateHost(configure: b =>
        {
            b.UseSetting("Seed:Demo", "false");
            b.UseSetting("Seed:Owner:Email", "boss@rawaq.example");
            b.UseSetting("Seed:Owner:Password", "weak");
        });
        await using var strong = factory.CreateHost(configure: b =>
        {
            b.UseSetting("Seed:Demo", "false");
            b.UseSetting("Seed:Owner:Email", "boss@rawaq.example");
            b.UseSetting("Seed:Owner:Password", "B0ss!Passw0rd");
        });

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => weak.Services.SeedIdentityAsync());
        Assert.Contains("password policy", refused.Message, StringComparison.Ordinal);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM identity.users"));

        await strong.Services.SeedIdentityAsync();
        await strong.Services.SeedIdentityAsync();

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM identity.users"));
        var login = await IdentityApi.LoginAsync(factory.CreateBareClient(), "boss@rawaq.example", "B0ss!Passw0rd");
        Assert.True(login.Response.IsSuccessStatusCode);
        Assert.Equal(108, login.Body.GetProperty("user").GetProperty("permissions").GetArrayLength());
        Assert.False(login.Body.GetProperty("user").GetProperty("mustChangePassword").GetBoolean());
    }
}
