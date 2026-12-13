using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 05 starts with (spec 05 section 6). Nothing is seeded always (the <c>quote</c> counter is created by its first number).
/// Development only (<c>Seed:Demo=true</c>, while the quotes table is empty): <c>Q-0001</c> (a contact request, new, no lines) and <c>Q-0002</c>
/// (the designer, contacted: 8 doors WPC Modern 100x220 in oak with handle, lock and hinges = 856.000), and the counter at 2. Needs the master data
/// and catalog seeds first. The creation dates move back after the save (the save stamps "now").
/// </summary>
public sealed class SalesSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "sales:seed";
    private const string ModernSlug = "wpc-modern-door";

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
            if (!await db.Quotes.AnyAsync(token))
            {
                await SeedQuotesAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Sales seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedQuotesAsync(CancellationToken cancellationToken)
    {
        var contactDraft = new QuoteDraft("شركة الأفق للمقاولات", "+965 2255 0909", null, "الجهراء", "نحتاج عرض سعر لـ 60 باب لمشروع عمارات", QuoteSource.Contact, null);
        var contact = Quote.Create("Q-0001", contactDraft, [], clock.UtcNow).Value;
        db.Quotes.Add(contact);

        var created = clock.UtcNow.AddDays(-3);
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Slug == ModernSlug, cancellationToken);
        Quote? designer = null;
        if (product is not null)
        {
            var accessories = await db.Lookups.AsNoTracking()
                .Where(l => l.Kind == LookupKinds.Accessory && (l.Code == "handle" || l.Code == "lock" || l.Code == "hinges"))
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);
            var line = new QuoteLineDraft(
                product.Id,
                product.Name,
                product.NameEn,
                product.Type,
                product.Family,
                "oak",
                100,
                220,
                8,
                QuotePricing.ScaledUnitPrice(product.Price, 100, 220, product.Width, product.Height),
                [.. accessories.Select(a => new QuoteAccessoryDraft(a.Code, a.NameAr, a.NameEn, a.Price ?? 0m))]);
            var draft = new QuoteDraft(
                "منى عبدالرحمن", "+965 9977 1020", "mona@example.com", "مشرف", null, QuoteSource.Configurator, AddWorkDays(clock.Today.AddDays(-3), 9));
            designer = Quote.Create("Q-0002", draft, [line], created).Value;
            designer.ChangeStatus(QuoteStatus.Contacted, new QuoteStatusChange(created, clock.Today.AddDays(-3), QuoteSchedule.DefaultFollowUpDays), out _);
            db.Quotes.Add(designer);
        }

        await db.SaveChangesAsync(cancellationToken);

        var contactAt = clock.UtcNow.AddDays(-1);
        await db.Quotes.Where(q => q.Id == contact.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.CreatedAt, contactAt).SetProperty(q => q.StatusChangedAt, contactAt), cancellationToken);
        if (designer is not null)
        {
            var id = designer.Id;
            await db.Quotes.Where(q => q.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.CreatedAt, created).SetProperty(q => q.StatusChangedAt, created), cancellationToken);
        }

        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO numbering.counters (scope, year, value) VALUES ('quote', 0, 2) "
            + "ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, 2)",
            cancellationToken);
    }

    /// <summary>The front end addWorkDays: skips Friday and Saturday (the Kuwait weekend).</summary>
    private static DateOnly AddWorkDays(DateOnly from, int days)
    {
        var date = from;
        while (days > 0)
        {
            date = date.AddDays(1);
            if (date.DayOfWeek is not (DayOfWeek.Friday or DayOfWeek.Saturday))
            {
                days--;
            }
        }

        return date;
    }
}

public static class SalesSeedingExtensions
{
    /// <summary>Seeds the development quotes (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedSalesAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SalesSeeder>().SeedAsync(cancellationToken);
    }
}
