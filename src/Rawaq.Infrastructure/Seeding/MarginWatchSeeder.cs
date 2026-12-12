using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 23 starts with (spec 23 section 6). Always: nothing (the settings columns have their defaults). Development only (<c>Seed:Demo=true</c>, while the price history is empty): three price changes on
/// seed materials 3 to 10 days ago (the white PVC profile +18%, the tempered glass +12% from a purchase receipt, the hinges -5%), two open quotes and an order in the measure stage priced just above the cost
/// of their door, so the margin watch is not empty. Needs the catalog, sales, orders and inventory seeds first.
/// </summary>
public sealed class MarginWatchSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "margin-watch:seed";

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
            if (!await db.CostChanges.AnyAsync(token))
            {
                await SeedDataAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Margin watch seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedDataAsync(CancellationToken cancellationToken)
    {
        var names = InventorySeedCatalog.Items;
        var changes = new (int Number, decimal Factor, int DaysAgo, CostChangeSource Source, string? Ref)[]
        {
            (1, 1.18m, 9, CostChangeSource.Manual, null),
            (10, 1.12m, 5, CostChangeSource.PoReceive, "PO-0001"),
            (7, 0.95m, 3, CostChangeSource.Manual, null),
        };
        var stockNames = changes.Select(c => names[c.Number - 1].Name).ToList();
        var items = await db.StockItems.Where(i => stockNames.Contains(i.Name)).ToListAsync(cancellationToken);
        if (items.Count < changes.Length)
        {
            return;
        }

        var now = clock.UtcNow;
        foreach (var (number, factor, daysAgo, source, reference) in changes)
        {
            var item = items.Single(i => i.Name == names[number - 1].Name);
            var oldCost = item.Cost;
            var newCost = decimal.Round(oldCost * factor, 3, MidpointRounding.AwayFromZero);
            if (item.SetCost(newCost).IsFailure || CostChange.Record(item.Id, oldCost, newCost, source, null, reference, now.AddDays(-daysAgo), null) is not { } change)
            {
                continue;
            }

            db.CostChanges.Add(change);
        }

        await db.SaveChangesAsync(cancellationToken);

        var productNames = CatalogSeedCatalog.Products.Take(2).Select(p => p.NameEn).ToList();
        var products = await db.Products.AsNoTracking().Include(p => p.Colors).Where(p => productNames.Contains(p.NameEn)).ToListAsync(cancellationToken);
        var customer = await db.Customers.AsNoTracking().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (products.Count < 2 || customer is null)
        {
            return;
        }

        var ordered = productNames.Select(n => products.Single(p => p.NameEn == n)).ToList();
        var costs = new List<decimal>();
        foreach (var product in ordered)
        {
            costs.Add(await MaterialCostAsync(product, cancellationToken));
        }

        // Two open quotes (the second one already contacted) priced about 11% over the cost of their door.
        var firstQuote = await NextNumberAsync(db.Quotes.Select(q => q.No), "Q-", cancellationToken);
        var quoteNos = new[] { Quote.FormatNo(firstQuote), Quote.FormatNo(firstQuote + 1) };
        for (var i = 0; i < 2; i++)
        {
            var product = ordered[i];
            var line = new QuoteLineDraft(
                product.Id, product.Name, product.NameEn, product.Type, product.Family, product.ColorCodes[0], product.Width, product.Height, i + 2,
                decimal.Round(costs[i] * 1.12m, 3, MidpointRounding.AwayFromZero), []);
            var quote = Quote.Create(quoteNos[i], new QuoteDraft(i == 0 ? "فهد العنزي" : "مريم الكندري", "+965 9900 12" + (30 + i), null, "الكويت", "من بيانات تنبيه الهامش التجريبية", QuoteSource.Configurator, null), [line], now.AddDays(-(i + 1))).Value;
            if (i == 1)
            {
                quote.ChangeStatus(QuoteStatus.Contacted, new QuoteStatusChange(now.AddDays(-1), DateOnly.FromDateTime(now.AddDays(-1).UtcDateTime), QuoteSchedule.DefaultFollowUpDays), out _);
            }

            db.Quotes.Add(quote);
        }

        // An order still in the measure stage, priced about 18% over the cost.
        var year = clock.Today.Year;
        var orderNumber = await NextNumberAsync(db.Orders.Where(o => o.No.StartsWith("ORD-" + year + "-")).Select(o => o.No), "ORD-" + year + "-", cancellationToken);
        var first = ordered[0];
        var draft = new OrderDraft(
            customer.Id, "فيلا الشاطئ", clock.Today.AddDays(14), null,
            [new OrderItemDraft(null, first.Id, 4, decimal.Round(costs[0] * 1.18m, 3, MidpointRounding.AwayFromZero), first.ColorCodes[0], first.Width, first.Height)]);
        db.Orders.Add(Order.Create(Order.FormatNo(year, orderNumber), draft, clock.Today, now).Value);
        await db.SaveChangesAsync(cancellationToken);

        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO numbering.counters (scope, year, value) VALUES ('quote', 0, {0}) ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, {0})",
            [firstQuote + 1],
            cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO numbering.counters (scope, year, value) VALUES ('order', {0}, {1}) ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, {1})",
            [(short)year, orderNumber],
            cancellationToken);
    }

    /// <summary>The material cost of one door at the items' current costs (the lines of the product's own colour, the others averaged), as part 23 R4 does for a door of the product's size.</summary>
    private async Task<decimal> MaterialCostAsync(Product product, CancellationToken cancellationToken)
    {
        var lines = await (from l in db.Set<BomLine>().AsNoTracking()
                           join i in db.StockItems.AsNoTracking() on l.StockItemId equals i.Id
                           where l.ProductId == product.Id
                           select new { l.QtyPerDoor, l.WastePct, l.Color, i.Cost })
            .ToListAsync(cancellationToken);
        var colors = Math.Max(1, product.Colors.Count);
        return decimal.Round(
            lines.Sum(l => decimal.Round(decimal.Round(l.QtyPerDoor * (1 + (l.WastePct / 100m)), 4) * l.Cost, 3) * (l.Color is null ? 1m : 1m / colors)),
            3,
            MidpointRounding.AwayFromZero);
    }

    private static async Task<long> NextNumberAsync(IQueryable<string> numbers, string prefix, CancellationToken cancellationToken)
    {
        var all = await numbers.ToListAsync(cancellationToken);
        var highest = all
            .Select(n => long.TryParse(n.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0)
            .DefaultIfEmpty(0)
            .Max();
        return highest + 1;
    }
}

public static class MarginWatchSeedingExtensions
{
    /// <summary>Seeds the development price changes, quotes and order (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedMarginWatchAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MarginWatchSeeder>().SeedAsync(cancellationToken);
    }
}
