using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The catalog part 03 starts with (spec 03 section 7). Always (while the products table is empty and <c>Seed:Catalog</c> is not false):
/// the ten products with their colours. Development only (<c>Seed:Demo=true</c>, each only while its table is empty): the ten cost
/// profiles and the ten BOM headers. Needs the master data seed first (types, families and colours are lookups).
/// </summary>
public sealed class CatalogSeeder(ApplicationDbContext db, IDbLocks locks, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "catalog:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var demo = configuration.GetValue<bool>("Seed:Demo");
        if (demo && !environment.AllowsDemoData())
        {
            throw new InvalidOperationException("Seed:Demo is allowed only in Development.");
        }

        var products = configuration.GetValue("Seed:Catalog", true);
        if (!products && !demo)
        {
            return;
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            if (products)
            {
                await SeedProductsAsync(token);
            }

            if (demo)
            {
                await SeedCostProfilesAsync(token);
                await SeedBomHeadersAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Catalog seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedProductsAsync(CancellationToken cancellationToken)
    {
        if (await db.Products.AnyAsync(cancellationToken))
        {
            return;
        }

        var taken = new List<string>();
        foreach (var seed in CatalogSeedCatalog.Products)
        {
            var slug = ProductSlug.Make(seed.NameEn, taken);
            taken.Add(slug);
            var draft = new ProductDraft(seed.Type, seed.Family, seed.Name, seed.NameEn, seed.Width, seed.Height, seed.Price, seed.Colors, true, seed.Description);
            var created = Product.Create(draft, slug);
            db.Products.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad product seed {seed.NameEn}: {created.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedCostProfilesAsync(CancellationToken cancellationToken)
    {
        if (await db.CostProfiles.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var product in await db.Products.AsNoTracking().Select(p => new { p.Id, p.NameEn, p.Price }).ToListAsync(cancellationToken))
        {
            var draft = new CostProfileDraft(
                decimal.Round(product.Price * CatalogSeedCatalog.MaterialShare, 3),
                decimal.Round(product.Price * CatalogSeedCatalog.LaborShare, 3),
                CatalogSeedCatalog.OverheadPct);
            var created = CostProfile.Create(product.Id, draft);
            db.CostProfiles.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad cost seed {product.NameEn}: {created.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedBomHeadersAsync(CancellationToken cancellationToken)
    {
        if (await db.Boms.AnyAsync(cancellationToken))
        {
            return;
        }

        var byName = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.NameEn, p => p.Id, cancellationToken);
        foreach (var header in CatalogSeedCatalog.BomHeaders)
        {
            var nameEn = CatalogSeedCatalog.Products[header.ProductIndex].NameEn;
            if (!byName.TryGetValue(nameEn, out var productId))
            {
                continue;
            }

            var draft = new BomDraft([], new ProcessMinutes(header.Cutting, header.Assembly, header.Finishing, header.Packing));
            var created = Bom.Create(productId, draft);
            db.Boms.Add(created.IsSuccess ? created.Value : throw new InvalidOperationException($"Bad BOM seed {nameEn}: {created.Error.Code}"));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

public static class CatalogSeedingExtensions
{
    /// <summary>Seeds the products (and, in development, cost profiles and BOM headers). Safe to run on every start.</summary>
    public static async Task SeedCatalogAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogSeeder>().SeedAsync(cancellationToken);
    }
}
