using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>
/// The data part 19 starts with (spec 19 section 7). Always: nothing here (the settings default to 12 and 12 in the column defaults, the reminder template is added by the messaging seeder, and the migration made the door
/// units of the orders that were already installed). Development only (<c>Seed:Demo=true</c>): door units for the seed orders at the Installed stage that have none (the seed moves orders straight to a stage, without
/// the stage service), then, while there are no tickets, six service tickets in different states on those doors, one door whose warranty ended and one whose maintenance is due today.
/// </summary>
public sealed class AftersalesSeeder(ApplicationDbContext db, IDbLocks locks, IClock clock, IConfiguration configuration, IHostEnvironment environment)
{
    private const string SeedLock = "aftersales:seed";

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
            await SeedDoorUnitsAsync(token);
            if (!await db.ServiceTickets.AnyAsync(token))
            {
                await SeedTicketsAsync(token);
            }

            return Result.Success();
        }, cancellationToken);

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"After-sales seeding failed: {result.Error.Code}");
        }
    }

    private async Task SeedDoorUnitsAsync(CancellationToken cancellationToken)
    {
        var withUnits = await db.DoorUnits.Select(u => u.OrderId).Distinct().ToListAsync(cancellationToken);
        var orders = await db.Orders.AsNoTracking().Where(o => o.Stage == OrderStages.Installed && !withUnits.Contains(o.Id)).OrderBy(o => o.No).ToListAsync(cancellationToken);
        if (orders.Count == 0)
        {
            return;
        }

        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.WarrantyDefaultMonths, s.MaintenanceIntervalMonths }).FirstAsync(cancellationToken);
        var teams = await db.Teams.AsNoTracking().Where(t => t.Kind == TeamKind.Installation && t.Active).OrderBy(t => t.Name).Select(t => (Guid?)t.Id).ToListAsync(cancellationToken);
        foreach (var order in orders)
        {
            var items = await db.Set<OrderItem>().AsNoTracking().Where(i => i.OrderId == order.Id).OrderBy(i => i.LineNo).ToListAsync(cancellationToken);
            var productIds = items.Select(i => i.ProductId).Distinct().ToList();
            var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
            var team = teams.Count == 0 ? null : teams[Math.Abs(order.No.GetHashCode(StringComparison.Ordinal)) % teams.Count];
            foreach (var item in items.Where(i => products.ContainsKey(i.ProductId)))
            {
                var product = products[item.ProductId];
                for (var unit = 1; unit <= item.Qty; unit++)
                {
                    db.DoorUnits.Add(DoorUnit.Issue(new DoorUnitDraft(
                        order.Id, order.No, item.LineNo, unit, product.Id, product.Name, product.NameEn, product.Family, item.Color, item.Width, item.Height,
                        KuwaitDays.DateOf(order.StageChangedAt), team, settings.WarrantyDefaultMonths, settings.MaintenanceIntervalMonths)));
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedTicketsAsync(CancellationToken cancellationToken)
    {
        var units = await db.DoorUnits.OrderBy(u => u.Code).Take(8).ToListAsync(cancellationToken);
        if (units.Count < 6)
        {
            return;
        }

        var today = clock.Today;
        var now = clock.UtcNow;
        var teamId = await db.Teams.AsNoTracking().Where(t => t.Active).OrderBy(t => t.Name).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
        var calendar = new WorkCalendar([0, 1, 2, 3, 4]);

        // One door whose warranty ended a month ago and one whose maintenance is due today.
        Require(units[5].Correct(today.AddMonths(-13), 12, null, today), "expired warranty");
        Require(units[6 % units.Count].Correct(today.AddMonths(-12), 24, today, today), "maintenance due");

        var number = 0;
        ServiceTicket Make(DoorUnit unit, TicketSource source, string name, string phone, string text)
        {
            number++;
            var ticket = ServiceTicket.Create(ServiceTicket.FormatNo(today.Year, number), source, unit.OrderId, unit.Id, name, phone, text, unit.WarrantyActive(today)).Value;
            db.ServiceTickets.Add(ticket);
            return ticket;
        }

        var open = Make(units[0], TicketSource.Public, "أحمد الفهد", "+965 9911 2200", "الباب يحتك بالأرضية ويحتاج ضبط المفصلات.");
        var scheduled = Make(units[1], TicketSource.Staff, "سارة المطيري", "+965 9922 3300", "القفل يعلق أحياناً عند الإغلاق.");
        var visit = calendar.FirstWorkDay(today.AddDays(1));
        if (teamId is { } team)
        {
            Require(scheduled.Schedule(visit, JobWindow.Am, team, today, calendar), "schedule");
        }

        var done = Make(units[2], TicketSource.Public, "خالد العجمي", "+965 9933 4400", "تغيّر لون الحافة السفلية بعد التنظيف.");
        Require(done.ChangeStatus(ServiceTicketStatus.Done, "تم استبدال الحافة وتلميع الباب.", null, now.AddDays(-2)), "done");
        var closed = Make(units[3], TicketSource.Public, "منى الرشيد", "+965 9944 5500", "طلب مكرر لنفس المشكلة.");
        Require(closed.ChangeStatus(ServiceTicketStatus.Closed, "مكرر، عولج بالطلب السابق.", null, now.AddDays(-5)), "closed");
        var cancelled = Make(units[4], TicketSource.Staff, "فهد السالم", "+965 9955 6600", "ألغى العميل الطلب بعد حل المشكلة بنفسه.");
        Require(cancelled.ChangeStatus(ServiceTicketStatus.Cancelled, null, null, now.AddDays(-7)), "cancelled");
        var paid = Make(units[5], TicketSource.Public, "نورة الصباح", "+965 9966 7700", "كسر في زاوية الباب بعد انتهاء الضمان.");
        Require(paid.Update(paid.ContactName, paid.ContactPhone, paid.Description, false, 15m, null), "paid");
        _ = open;

        await db.SaveChangesAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO numbering.counters (scope, year, value) VALUES ('service', {0}, {1}) ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, {1})",
            [today.Year, number],
            cancellationToken);
    }

    private static void Require(Result result, string what)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Bad after-sales seed ({what}): {result.Error.Code}");
        }
    }
}

public static class AftersalesSeedingExtensions
{
    /// <summary>Seeds the development door units and tickets (only with Seed:Demo). Safe to run on every start.</summary>
    public static async Task SeedAftersalesAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AftersalesSeeder>().SeedAsync(cancellationToken);
    }
}
