using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Crm;

/// <summary>Spec 04 section 6: the development seed (12 customers, 5 contacts, 4 activities) and the database constraints.</summary>
[Collection(ApiCollection.Name)]
public sealed class CrmSeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetCrmAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_development_seed_matches_the_front_end_seed()
    {
        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM crm.customers"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.customers WHERE status = 'inactive'"));
        Assert.Equal("ورشة الإتقان", await factory.ScalarAsync("SELECT name FROM crm.customers WHERE status = 'inactive'"));
        Assert.Equal(CrmSeedCatalog.CustomerId(4).ToString(), await factory.ScalarAsync("SELECT id FROM crm.customers WHERE name = 'فهد محمد العجمي'"));
        Assert.Equal("96599123456", await factory.ScalarAsync("SELECT phone_digits FROM crm.customers WHERE name = 'فهد محمد العجمي'"));
        Assert.Equal("customer-type", await factory.ScalarAsync("SELECT type_kind FROM crm.customers LIMIT 1"));
        Assert.True(await factory.CountAsync("SELECT count(*) FROM crm.customers WHERE created_at < now() - interval '250 days'") >= 2);
        Assert.Equal(5, await factory.CountAsync("SELECT count(*) FROM crm.contacts"));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM crm.activities"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'payment'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'pay'"));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing_while_the_tables_are_not_empty()
    {
        await factory.Services.SeedCrmAsync();
        await factory.Services.SeedCrmAsync();

        Assert.Equal(12, await factory.CountAsync("SELECT count(*) FROM crm.customers"));
        Assert.Equal(5, await factory.CountAsync("SELECT count(*) FROM crm.contacts"));
        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM crm.activities"));
    }

    [Fact]
    public async Task The_database_refuses_a_short_phone_a_wrong_kind_a_missing_type_a_bad_status_and_a_used_type_delete()
    {
        const string insert = "INSERT INTO crm.customers (id, name, type, type_kind, phone, status, created_at) VALUES (gen_random_uuid(), ";

        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'x', 'individual', 'customer-type', '12-34', 'active', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'x', 'individual', 'door-type', '99123456', 'active', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'x', 'alien', 'customer-type', '99123456', 'active', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'x', 'individual', 'customer-type', '99123456', 'gone', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync(insert + "'', 'individual', 'customer-type', '99123456', 'active', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("INSERT INTO crm.contacts (id, name, phone, created_at) VALUES (gen_random_uuid(), 'x', '123', now())"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("INSERT INTO crm.activities (id, at, kind, text) VALUES (gen_random_uuid(), now(), 'pay', 'x')"));
        await Assert.ThrowsAnyAsync<Exception>(() => factory.ExecuteAsync("DELETE FROM masterdata.lookups WHERE kind = 'customer-type' AND code = 'contractor'"));
    }

    [Fact]
    public async Task A_deleted_user_leaves_the_activity_line_with_no_actor()
    {
        var userId = Guid.CreateVersion7();
        await factory.ExecuteAsync($"""
            INSERT INTO identity.users (id, email, name, name_en, phone, avatar_color, role_id, status, department, job_title, mfa_enabled,
                    failed_logins, must_change_password, password_hash, password_changed_at, security_stamp, created_at)
                VALUES ('{userId}', 'gone@probe.test', 'Gone', '', '', '#7b7476', (SELECT id FROM identity.roles LIMIT 1), 'active', '', '', false, 0, false, 'x', now(), 's', now());
            INSERT INTO crm.activities (id, at, kind, text, actor_id) VALUES ('{Guid.CreateVersion7()}', now(), 'order', 'x', '{userId}');
            DELETE FROM identity.users WHERE id = '{userId}';
            """);

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE text = 'x' AND actor_id IS NULL"));
    }
}
