using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The master data part 02 starts with (spec 02 section 7), always and idempotent: the 50 lookups are added by (kind, code) when missing
/// and never overwritten (the owner may have edited them), the settings document is created when absent, and the six site projects
/// are added only while the projects table is empty.
/// </summary>
public sealed class MasterDataSeeder(ApplicationDbContext db, IDbLocks locks)
{
    private const string SeedLock = "masterdata:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            await SeedLookupsAsync(token);
            await SeedSettingsAsync(token);
            await SeedProjectsAsync(token);
            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Master data seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedLookupsAsync(CancellationToken cancellationToken)
    {
        var existing = (await db.Lookups.Select(l => new { l.Kind, l.Code }).ToListAsync(cancellationToken))
            .Select(l => new LookupRef(l.Kind, l.Code))
            .ToHashSet();

        var missing = MasterDataSeedCatalog.Lookups.Where(d => !existing.Contains(new LookupRef(d.Kind, d.Code!))).ToList();

        // Check items point at defect categories (same table): save the categories first so the foreign key finds them.
        foreach (var batch in new[] { missing.Where(d => d.Kind != LookupKinds.CheckItem), missing.Where(d => d.Kind == LookupKinds.CheckItem) })
        {
            foreach (var draft in batch)
            {
                var created = Lookup.Create(draft, draft.Code!);
                db.Lookups.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad lookup seed {draft.Kind}/{draft.Code}: {created.Error.Code}"));
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedSettingsAsync(CancellationToken cancellationToken)
    {
        if (await db.AppSettings.AnyAsync(cancellationToken))
        {
            return;
        }

        var created = AppSettings.Create(
            MasterDataSeedCatalog.Sizes, MasterDataSeedCatalog.Presets, MasterDataSeedCatalog.Contact, MasterDataSeedCatalog.Production, MasterDataSeedCatalog.Planning);
        db.AppSettings.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad settings seed: {created.Error.Code}"));
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedProjectsAsync(CancellationToken cancellationToken)
    {
        if (await db.SiteProjects.AnyAsync(cancellationToken))
        {
            return;
        }

        var order = 1;
        foreach (var seed in MasterDataSeedCatalog.Projects)
        {
            var created = SiteProject.Create(new SiteProjectDraft(
                seed.Sector, seed.NameAr, seed.NameEn, seed.CityAr, seed.CityEn, seed.Doors, seed.Year, seed.Family, seed.Color, true, order++));
            db.SiteProjects.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad project seed {seed.NameEn}: {created.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

public static class MasterDataSeedingExtensions
{
    /// <summary>Seeds the lookups, the settings document and the site projects. Safe to run on every start.</summary>
    public static async Task SeedMasterDataAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MasterDataSeeder>().SeedAsync(cancellationToken);
    }
}
