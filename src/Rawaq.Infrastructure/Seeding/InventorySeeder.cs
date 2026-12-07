using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 07 starts with (spec 07 section 6). Nothing is seeded always (the counters appear at first use). Development only (<c>Seed:Demo=true</c>, while the stock table is empty): the 14 items
/// of <see cref="InventorySeedCatalog"/>, the vouchers ISS-0007..0009 tied to the seed orders, the purchase orders PO-0001..0003, and a ledger that explains every balance: an opening move for the
/// difference, then the manual moves, the voucher issues and the receipt of the received order, so <c>qty = sum of deltas</c> holds. The BOM lines of the front end <c>seedBoms()</c> go on the BOM
/// headers part 03 seeded (while no BOM has a line). Needs the master data, catalog and order seeds first.
/// </summary>
public sealed class InventorySeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "inventory:seed";

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>("Seed:Demo"))
        {
            return;
        }

        if (environment.IsProduction())
        {
            throw new InvalidOperationException("Seed:Demo must not be enabled in production.");
        }

        var result = await db.InTransactionAsync(async token =>
        {
            await locks.AcquireAsync(SeedLock, token);
            if (!await db.StockItems.AnyAsync(token))
            {
                await SeedStockAsync(token);
            }

            if (await db.StockItems.AnyAsync(token) && !await db.Set<BomLine>().AnyAsync(token))
            {
                await SeedBomLinesAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Inventory seeding failed: {result.Error.Code}");
        }
    }

    private static DateTimeOffset At(DateOnly day, int hour) => KuwaitDays.StartOf(day).AddHours(hour);

    private async Task SeedStockAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var now = clock.UtcNow;

        var items = new Dictionary<int, StockItem>();
        foreach (var seed in InventorySeedCatalog.Items)
        {
            var item = StockItem.Create(new StockItemDraft(seed.Name, seed.Category, seed.Unit, seed.Min, seed.Cost, seed.Supplier, seed.MaterialKey, true, seed.LeadDays));
            items[seed.Number] = item.IsSuccess ? item.Value : throw new InvalidOperationException($"Bad stock seed {seed.Number}: {item.Error.Code}");
            db.StockItems.Add(items[seed.Number]);
        }

        // The moves each item must have, apart from its opening balance: (when, kind, qty, business date, ref, note, source, source id).
        var moves = items.Keys.ToDictionary(k => k, _ => new List<(DateTimeOffset At, StockMoveKind Kind, decimal Qty, DateOnly Date, string? Ref, string? Note, StockMoveSource Source, Guid? SourceId)>());

        foreach (var m in InventorySeedCatalog.ManualMoves)
        {
            var date = today.AddDays(m.DayOffset);
            moves[m.StockNumber].Add((At(date, 8), m.Kind == "in" ? StockMoveKind.In : StockMoveKind.Out, m.Qty, date, m.Ref, m.Note, StockMoveSource.Manual, null));
        }

        var seedOrders = await OrdersAsync(cancellationToken);
        foreach (var seed in InventorySeedCatalog.Vouchers)
        {
            var date = today.AddDays(seed.DayOffset);
            var order = seedOrders.GetValueOrDefault(seed.OrderNumber);
            var orderId = order.Id;
            var draft = new VoucherDraft(orderId == default ? null : orderId, date, null, [.. seed.Lines.Select(l => new VoucherLineDraft(items[l.StockNumber].Id, l.Qty))]);
            var voucher = Voucher.Create(Voucher.FormatNo(seed.Number), draft);
            if (voucher.IsFailure)
            {
                throw new InvalidOperationException($"Bad voucher seed {seed.Number}: {voucher.Error.Code}");
            }

            if (seed.Issued)
            {
                Require(voucher.Value.Issue(seed.IssuedBy, At(date, 9)), $"voucher {seed.Number}");
                var orderNo = orderId == default ? null : order.No;
                foreach (var l in seed.Lines)
                {
                    moves[l.StockNumber].Add((At(date, 9), StockMoveKind.Out, l.Qty, date, voucher.Value.No, orderNo, StockMoveSource.VoucherIssue, voucher.Value.Id));
                }
            }

            db.Vouchers.Add(voucher.Value);
        }

        foreach (var seed in InventorySeedCatalog.PurchaseOrders)
        {
            var date = today.AddDays(seed.DayOffset);
            var draft = new PurchaseOrderDraft(seed.Supplier, date, today.AddDays(seed.ExpectedDayOffset), seed.Notes, [.. seed.Lines.Select(l => new PoLineDraft(items[l.StockNumber].Id, l.Qty, l.UnitCost))]);
            var order = PurchaseOrder.Create(PurchaseOrder.FormatNo(seed.Number), draft);
            if (order.IsFailure)
            {
                throw new InvalidOperationException($"Bad purchase order seed {seed.Number}: {order.Error.Code}");
            }

            if (seed.Status is "sent" or "received")
            {
                Require(order.Value.Send(At(date, 10)), $"purchase order {seed.Number}");
            }

            if (seed.Status == "received")
            {
                var receivedOn = today.AddDays(seed.ExpectedDayOffset);
                Require(order.Value.Receive(At(receivedOn, 11)), $"purchase order {seed.Number}");
                foreach (var l in seed.Lines)
                {
                    moves[l.StockNumber].Add((At(receivedOn, 11), StockMoveKind.In, l.Qty, receivedOn, order.Value.No, null, StockMoveSource.PoReceive, order.Value.Id));
                }
            }

            db.PurchaseOrders.Add(order.Value);
        }

        // The ledger: an opening adjust for what the moves do not explain, then the moves in time order.
        foreach (var seed in InventorySeedCatalog.Items)
        {
            var item = items[seed.Number];
            var list = moves[seed.Number].OrderBy(m => m.At).ToList();
            var opening = seed.Qty - list.Sum(m => m.Kind == StockMoveKind.In ? m.Qty : -m.Qty);
            if (opening < 0)
            {
                throw new InvalidOperationException($"Bad stock seed {seed.Number}: the moves take more than the balance.");
            }

            if (opening > 0)
            {
                var day = today.AddDays(InventorySeedCatalog.OpeningDayOffset);
                Add(item.Post(StockMoveKind.Adjust, opening, day, today, "OPEN", null, StockMoveSource.Opening, null, At(day, 8), null, false), seed.Number);
            }

            foreach (var m in list)
            {
                Add(item.Post(m.Kind, m.Qty, m.Date, today, m.Ref, m.Note, m.Source, m.SourceId, m.At < now ? m.At : now, null, false), seed.Number);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var voucherNo = (long)InventorySeedCatalog.Vouchers.Max(v => v.Number);
        var poNo = (long)InventorySeedCatalog.PurchaseOrders.Max(p => p.Number);
        await SetCounterAsync("voucher", voucherNo, cancellationToken);
        await SetCounterAsync("purchase-order", poNo, cancellationToken);
    }

    private void Add(Result<StockPosting> posted, int number)
    {
        if (posted.IsFailure)
        {
            throw new InvalidOperationException($"Bad stock seed {number}: {posted.Error.Code}");
        }

        db.StockMoves.Add(posted.Value.Move);
    }

    private async Task SeedBomLinesAsync(CancellationToken cancellationToken)
    {
        var ids = await db.StockItems.AsNoTracking().ToDictionaryAsync(i => i.Name, i => i.Id, cancellationToken);
        var products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.NameEn, p => p.Id, cancellationToken);
        var now = clock.UtcNow;
        foreach (var seed in InventorySeedCatalog.Boms)
        {
            var productId = products.GetValueOrDefault(CatalogSeedCatalog.Products[seed.ProductIndex].NameEn);
            var bom = productId == default ? null : await db.Boms.FirstOrDefaultAsync(b => b.Id == productId, cancellationToken);
            if (bom is null)
            {
                continue;
            }

            var lines = seed.Lines.Select(l => ToDraft(l, ids)).ToList();
            Require(bom.Update(new BomDraft(lines, bom.ProcessMinutes), now, null), $"BOM {seed.ProductIndex}");
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Sheet materials (profiles, the board, films, edge band, glass) scale with the door area (part 12); hardware and consumables do not.</summary>
    private static BomLineDraft ToDraft(BomLineSeed l, Dictionary<string, Guid> ids)
    {
        var item = InventorySeedCatalog.Items.Single(i => i.Number == l.StockNumber);
        var key = item.MaterialKey;
        var scales = key is not null && (key.StartsWith("profile_", StringComparison.Ordinal) || key.StartsWith("film_", StringComparison.Ordinal) || key is "board_wpc" or "edge" or "glass");
        return new BomLineDraft(ids[item.Name], l.QtyPerDoor, l.WastePct, l.Color, scales);
    }

    /// <summary>The seed orders by their number (1..28): the order whose number ends with <c>-NNNNN</c> (the year is part of it).</summary>
    private async Task<Dictionary<int, (Guid Id, string No)>> OrdersAsync(CancellationToken cancellationToken)
    {
        var wanted = InventorySeedCatalog.Vouchers.Select(v => v.OrderNumber).Distinct().ToList();
        var orders = await db.Orders.AsNoTracking().Select(o => new { o.Id, o.No }).ToListAsync(cancellationToken);
        var result = new Dictionary<int, (Guid Id, string No)>();
        foreach (var n in wanted)
        {
            var suffix = "-" + n.ToString("00000", System.Globalization.CultureInfo.InvariantCulture);
            var found = orders.FirstOrDefault(o => o.No.EndsWith(suffix, StringComparison.Ordinal));
            if (found is not null)
            {
                result[n] = (found.Id, found.No);
            }
        }

        return result;
    }

    private async Task SetCounterAsync(string scope, long value, CancellationToken cancellationToken)
    {
        short year = 0;
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO numbering.counters (scope, year, value) VALUES ({scope}, {year}, {value})
            ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, {value})
            """,
            cancellationToken);
    }

    private static void Require(Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad inventory seed ({what}): {result.Error.Code}");
        }
    }
}

public static class InventorySeedingExtensions
{
    /// <summary>Seeds the development inventory (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedInventoryAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<InventorySeeder>().SeedAsync(cancellationToken);
    }
}
