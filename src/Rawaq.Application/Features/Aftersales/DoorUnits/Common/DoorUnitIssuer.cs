using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>
/// R1 to R3 (spec 19): when an order reaches the Installed stage, by any road, one door unit is added for every <c>(line, unit)</c> the order does not have yet (unit 1 to the quantity of the line), so a second pass
/// (back to stage 4 and forward again, R4) adds nothing. The install day is the Kuwait day of the last done installation job (R2: also one that is done in this very transaction), else today; the team is the team of
/// that job. The warranty is the months of the product's family (<c>door-family</c> lookup) or the default of the settings; the first maintenance is one interval after the install day (none when the interval is 0).
/// It only adds entities: the stage service's caller saves them with the stage change.
/// </summary>
internal sealed class DoorUnitIssuer(IApplicationDbContext db, IClock clock) : IOrderStageObserver
{
    public async Task OnStageChangedAsync(Order order, StageMove move, CancellationToken cancellationToken)
    {
        if (move.ToStage != OrderStages.Installed || move.FromStage == OrderStages.Installed)
        {
            return;
        }

        var orderId = order.Id;
        var items = await db.Set<OrderItem>().AsNoTracking().Where(i => i.OrderId == orderId).OrderBy(i => i.LineNo).ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            return;
        }

        var have = (await db.DoorUnits.AsNoTracking().Where(u => u.OrderId == orderId).Select(u => new { u.LineNo, u.UnitNo }).ToListAsync(cancellationToken))
            .Select(u => (u.LineNo, u.UnitNo)).ToHashSet();
        foreach (var tracked in db.DoorUnits.Local.Where(u => u.OrderId == orderId))
        {
            have.Add((tracked.LineNo, tracked.UnitNo));
        }

        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.WarrantyDefaultMonths, s.MaintenanceIntervalMonths }).FirstAsync(cancellationToken);
        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.NameEn, p.Family }).ToDictionaryAsync(p => p.Id, cancellationToken);
        var families = products.Values.Select(p => p.Family).Distinct().ToList();
        var familyMonths = await db.Lookups.AsNoTracking().Where(l => l.Kind == LookupKinds.DoorFamily && families.Contains(l.Code) && l.WarrantyMonths != null)
            .Select(l => new { l.Code, Months = l.WarrantyMonths!.Value }).ToDictionaryAsync(l => l.Code, l => (int)l.Months, StringComparer.Ordinal, cancellationToken);

        var (installedOn, teamId) = await InstallationAsync(orderId, clock.Today, cancellationToken);

        foreach (var item in items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
            {
                continue;
            }

            var months = familyMonths.TryGetValue(product.Family, out var own) ? own : settings.WarrantyDefaultMonths;
            for (var unit = 1; unit <= item.Qty; unit++)
            {
                if (have.Contains((item.LineNo, (short)unit)))
                {
                    continue;
                }

                db.DoorUnits.Add(DoorUnit.Issue(new DoorUnitDraft(
                    orderId, order.No, item.LineNo, unit, item.ProductId, product.Name, product.NameEn, product.Family, item.Color, item.Width, item.Height,
                    installedOn, teamId, months, settings.MaintenanceIntervalMonths)));
            }
        }
    }

    /// <summary>R2: the day and team of the last done installation job (the saved ones and the one being completed now), or today and no team.</summary>
    private async Task<(DateOnly InstalledOn, Guid? TeamId)> InstallationAsync(Guid orderId, DateOnly today, CancellationToken cancellationToken)
    {
        var saved = await db.Jobs.AsNoTracking()
            .Where(j => j.OrderId == orderId && j.Kind == TeamKind.Installation && j.Status == JobStatus.Done && j.CompletedAt != null)
            .Select(j => new { j.TeamId, At = j.CompletedAt!.Value }).ToListAsync(cancellationToken);
        var inFlight = db.Jobs.Local.Where(j => j.OrderId == orderId && j.Kind == TeamKind.Installation && j.Status == JobStatus.Done && j.CompletedAt != null)
            .Select(j => new { j.TeamId, At = j.CompletedAt!.Value });
        var last = saved.Concat(inFlight).OrderByDescending(j => j.At).FirstOrDefault();
        return last is null ? (today, null) : (KuwaitTime.DayOf(last.At), last.TeamId);
    }
}
