using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 04 starts with (spec 04 section 6). Nothing is seeded always (customer types are lookups of part 02). Development only
/// (<c>Seed:Demo=true</c>, each only while its table is empty): 12 customers with fixed ids, 5 contacts, 4 activity lines. The creation
/// dates are moved back afterwards (the save stamps "now"). Needs the master data seed first (the customer types).
/// </summary>
public sealed class CrmSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "crm:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("Seed:Demo"))
        {
            return;
        }

        if (!environment.AllowsDemoData())
        {
            throw new InvalidOperationException("Seed:Demo is allowed only in Development.");
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            await SeedCustomersAsync(token);
            await SeedContactsAsync(token);
            await SeedActivitiesAsync(token);
            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"CRM seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedCustomersAsync(CancellationToken cancellationToken)
    {
        if (await db.Customers.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var seed in CrmSeedCatalog.Customers)
        {
            var draft = new CustomerDraft(seed.Name, seed.Type, seed.Phone, seed.Email, seed.City, seed.Status, null);
            var created = Customer.Create(draft, CrmSeedCatalog.CustomerId(seed.Number));
            db.Customers.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad customer seed c{seed.Number}: {created.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var seed in CrmSeedCatalog.Customers)
        {
            var id = CrmSeedCatalog.CustomerId(seed.Number);
            var at = clock.UtcNow.AddDays(-seed.CreatedDaysAgo);
            await db.Customers.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.CreatedAt, at), cancellationToken);
        }
    }

    private async Task SeedContactsAsync(CancellationToken cancellationToken)
    {
        if (await db.Contacts.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var seed in CrmSeedCatalog.Contacts)
        {
            var created = Contact.Create(new ContactDraft(seed.Name, seed.Phone, seed.Role, seed.Company, null), CrmSeedCatalog.ContactId(seed.Number));
            db.Contacts.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad contact seed t{seed.Number}: {created.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var seed in CrmSeedCatalog.Contacts)
        {
            var id = CrmSeedCatalog.ContactId(seed.Number);
            var at = clock.UtcNow.AddDays(-seed.CreatedDaysAgo);
            await db.Contacts.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.CreatedAt, at), cancellationToken);
        }
    }

    private async Task SeedActivitiesAsync(CancellationToken cancellationToken)
    {
        if (await db.Activities.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var seed in CrmSeedCatalog.Activities)
        {
            db.Activities.Add(Activity.Create(clock.UtcNow.AddHours(-seed.HoursAgo), seed.Kind, seed.Text, seed.TextEn, null, null, null, null));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

public static class CrmSeedingExtensions
{
    /// <summary>Seeds the development customers, contacts and activity lines (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedCrmAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CrmSeeder>().SeedAsync(cancellationToken);
    }
}
