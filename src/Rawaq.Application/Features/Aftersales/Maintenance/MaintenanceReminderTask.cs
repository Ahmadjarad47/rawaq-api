using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.Maintenance;

/// <summary>
/// R18 (spec 19): the daily task <c>aftersales-maintenance</c>. Every active door unit whose <c>next_maintenance_on</c> is today or earlier and whose order is not cancelled is grouped by order, and the customer gets
/// ONE reminder per order (not per door) through <see cref="ICustomerMessenger"/> with the dedupe key <c>maint:{orderId}:{earliest due day}</c>; then each of those doors moves its next maintenance one interval on (past
/// today) and counts the cycle. A customer with no usable phone is skipped (and counted in the run line), so the door stays due. Nothing is sent when the interval setting is 0. At most <see cref="MaxOrdersPerRun"/>
/// orders per run, so the first run after the migration does not flood the customers; the rest follow on the next days. It only adds entities: the runner saves and commits.
/// </summary>
internal sealed class MaintenanceReminderTask(IApplicationDbContext db, ICustomerMessenger messenger, IPublicSiteLinks links) : IDailyTask
{
    public const string TaskCode = "aftersales-maintenance";
    public const int MaxOrdersPerRun = 200;

    public string Code => TaskCode;

    public LocalizedText Name => new("تذكير الصيانة الدورية", "Periodic maintenance reminders");

    public async Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct)
    {
        var interval = await db.AppSettings.AsNoTracking().Select(s => (int)s.MaintenanceIntervalMonths).FirstAsync(ct);
        if (interval <= 0)
        {
            return new DailyTaskResult("التذكير متوقف (فترة الصيانة 0)");
        }

        var orderIds = await (from u in db.DoorUnits.AsNoTracking()
                              where u.Active && u.NextMaintenanceOn != null && u.NextMaintenanceOn <= day
                              join o in db.Orders.AsNoTracking() on u.OrderId equals o.Id
                              where o.Status != OrderStatus.Cancelled
                              group u by u.OrderId into g
                              orderby g.Min(x => x.NextMaintenanceOn), g.Key
                              select g.Key).Take(MaxOrdersPerRun).ToListAsync(ct);

        int queuedOrders = 0, doors = 0, skipped = 0;
        foreach (var orderId in orderIds)
        {
            var units = await db.DoorUnits.Where(u => u.OrderId == orderId && u.Active && u.NextMaintenanceOn != null && u.NextMaintenanceOn <= day)
                .OrderBy(u => u.LineNo).ThenBy(u => u.UnitNo).ToListAsync(ct);
            if (units.Count == 0)
            {
                continue;
            }

            var customer = await (from o in db.Orders.AsNoTracking()
                                  where o.Id == orderId
                                  join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                                  select new { c.Id, c.Name, c.Phone, c.Email }).FirstAsync(ct);
            var earliest = units.Min(u => u.NextMaintenanceOn!.Value);
            var result = await messenger.QueueAsync(
                new CustomerMessageDraft(
                    AftersalesTemplates.MaintenanceReminder,
                    new MessageRecipient(customer.Name, customer.Phone, customer.Email, customer.Id),
                    new Dictionary<string, string>
                    {
                        ["customerName"] = customer.Name,
                        ["doorCount"] = units.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["link"] = links.Door(units[0].PublicToken),
                    },
                    SubjectType: "orders",
                    SubjectId: orderId,
                    DedupeKey: $"maint:{orderId}:{earliest:yyyy-MM-dd}"),
                ct);

            if (result.Outcome is QueueOutcome.Queued or QueueOutcome.Duplicate)
            {
                foreach (var unit in units)
                {
                    unit.AdvanceMaintenance(day, interval);
                }

                if (result.Outcome == QueueOutcome.Queued)
                {
                    queuedOrders++;
                }

                doors += units.Count;
            }
            else
            {
                skipped++;
            }
        }

        return new DailyTaskResult($"أُضيف {queuedOrders} تذكير صيانة لـ {doors} باب، وتخطّي {skipped} طلب (بلا هاتف صالح أو القالب موقوف)");
    }
}
