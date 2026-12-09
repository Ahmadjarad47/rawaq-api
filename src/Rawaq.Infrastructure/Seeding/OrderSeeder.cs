using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 06 starts with (spec 06 section 6). Nothing is seeded always. Development only (<c>Seed:Demo=true</c>, while the orders table is
/// empty): the 28 orders of <see cref="OrderSeedCatalog"/> tied to the seed customers and products (<c>ORD-YYYY-NNNNN</c> with the year of the
/// order date), their payments, and the yearly <c>order</c> counters at the highest number used. The stamps are moved back afterwards (the save
/// stamps "now"). Needs the master data, catalog and CRM seeds first.
/// </summary>
public sealed class OrderSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "orders:seed";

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
            if (!await db.Orders.AnyAsync(token))
            {
                await SeedOrdersAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Orders seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedOrdersAsync(CancellationToken cancellationToken)
    {
        var names = CatalogSeedCatalog.Products.Select(p => p.NameEn).ToList();
        var products = await db.Products.AsNoTracking().Where(p => names.Contains(p.NameEn)).ToListAsync(cancellationToken);
        var customerIds = await db.Customers.AsNoTracking().Select(c => c.Id).ToListAsync(cancellationToken);
        if (products.Count < names.Count || CrmSeedCatalog.Customers.Any(c => !customerIds.Contains(CrmSeedCatalog.CustomerId(c.Number))))
        {
            return;
        }

        var today = clock.Today;
        var now = clock.UtcNow;
        var created = new List<(Order Order, OrderSeed Seed)>();
        var receipts = new Dictionary<int, long>();
        long invoices = 0;
        foreach (var seed in OrderSeedCatalog.Orders)
        {
            var orderDate = today.AddDays(seed.OrderDayOffset);
            var items = seed.Items.Select(i =>
            {
                var product = products.Single(p => p.NameEn == names[i.ProductIndex]);
                return new OrderItemDraft(null, product.Id, i.Qty, product.Price, i.Color, product.Width, product.Height);
            }).ToList();
            var draft = new OrderDraft(CrmSeedCatalog.CustomerId(seed.CustomerNumber), seed.Site, today.AddDays(seed.DueDayOffset), null, items);
            var order = Order.Create(Order.FormatNo(orderDate.Year, seed.Number), draft, orderDate, now).Value;

            foreach (var payment in seed.Payments)
            {
                var paidOn = today.AddDays(Math.Min(0, payment.DayOffset));
                Require(order.AddPayment(OrderPayment.FormatReceiptNo(paidOn.Year, receipts[paidOn.Year] = receipts.GetValueOrDefault(paidOn.Year) + 1), payment.Amount, paidOn, payment.Method, null, today, now, null), seed);
            }

            if (seed.Status == OrderStatus.Cancelled)
            {
                Require(order.Cancel(now), seed);
            }
            else if (seed.Stage > 0)
            {
                Require(order.MoveToStage(seed.Stage, now, out _), seed);
            }

            // Part 13: the first three live orders come with an issued invoice, so the invoice and the cancelled stamp can be tried.
            if (invoices < 3 && seed.Status != OrderStatus.Cancelled && order.CanIssueInvoice().IsSuccess)
            {
                Require(order.IssueInvoice(Order.FormatInvoiceNo(today.Year, ++invoices), now, null, out _), seed);
            }

            db.Orders.Add(order);
            created.Add((order, seed));
        }

        await db.SaveChangesAsync(cancellationToken);

        // The save stamps "now": move the instants back to the day of the order, and the stage change a day after it (never into the future).
        foreach (var (order, seed) in created)
        {
            var orderDate = today.AddDays(seed.OrderDayOffset);
            var createdAt = KuwaitDays.StartOf(orderDate).AddHours(6);
            var changedAt = createdAt.AddDays(1) < now ? createdAt.AddDays(1) : now;
            var id = order.Id;
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE sales.orders SET created_at = {createdAt}, stage_changed_at = {(seed.Stage > 0 || seed.Status == OrderStatus.Cancelled ? changedAt : createdAt)},
                    completed_at = CASE WHEN completed_at IS NULL THEN NULL ELSE {changedAt} END,
                    cancelled_at = CASE WHEN cancelled_at IS NULL THEN NULL ELSE {changedAt} END
                WHERE id = {id}
                """,
                cancellationToken);
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE sales.order_payments SET created_at = LEAST({now}, (paid_on::timestamp AT TIME ZONE 'Asia/Kuwait') + interval '7 hours')
                WHERE order_id = {id}
                """,
                cancellationToken);
        }

        await SetCounterAsync("invoice", (short)today.Year, invoices, cancellationToken);
        foreach (var (year, last) in receipts)
        {
            await SetCounterAsync("receipt", (short)year, last, cancellationToken);
        }

        foreach (var year in created.GroupBy(c => c.Order.OrderDate.Year))
        {
            var last = (long)year.Max(c => c.Seed.Number);
            var scope = "order";
            var y = (short)year.Key;
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO numbering.counters (scope, year, value) VALUES ({scope}, {y}, {last})
                ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, {last})
                """,
                cancellationToken);
        }
    }

    private async Task SetCounterAsync(string scope, short year, long last, CancellationToken cancellationToken)
    {
        if (last <= 0)
        {
            return;
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO numbering.counters (scope, year, value) VALUES ({scope}, {year}, {last})
            ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, {last})
            """,
            cancellationToken);
    }

    private static void Require(Result result, OrderSeed seed)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad order seed {seed.Number}: {result.Error.Code}");
        }
    }
}

public static class OrderSeedingExtensions
{
    /// <summary>Seeds the development orders (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedOrdersAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrderSeeder>().SeedAsync(cancellationToken);
    }
}
