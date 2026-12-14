using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>
/// Builds the QR job cards of some jobs (spec 16 R14) in a fixed number of queries whatever their count (<see cref="LoadAsync"/>): the jobs with their order and customer, the teams with their members, the order lines with the
/// product names, the colour names and the door unit codes (spec 19). The cards come back in the order of the ids asked.
/// </summary>
internal sealed class JobCardLoader(IApplicationDbContext db, IMasterDataReader master, IPublicSiteLinks links)
{
    public async Task<IReadOnlyList<JobCardDocument>> LoadAsync(IReadOnlyList<Guid> jobIds, DocumentLanguage language, CompanyInfo company, ContactInfo contact, CancellationToken cancellationToken)
    {
        if (jobIds.Count == 0)
        {
            return [];
        }

        var arabic = language == DocumentLanguage.Ar;
        var jobs = await (from j in db.Jobs.AsNoTracking()
                          where jobIds.Contains(j.Id)
                          join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          select new { j.Id, j.OrderId, o.No, j.Kind, j.Status, j.JobDate, j.Window, Customer = c.Name, c.Phone, j.Address, j.TeamId, j.Notes, OrderNotes = o.Notes })
            .ToListAsync(cancellationToken);

        var teamIds = jobs.Select(j => j.TeamId).Distinct().ToList();
        var teams = await db.Teams.AsNoTracking().Include(t => t.Members).Where(t => teamIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, cancellationToken);

        var orderIds = jobs.Select(j => j.OrderId).Distinct().ToList();
        var lines = await db.Orders.AsNoTracking().Where(o => orderIds.Contains(o.Id)).SelectMany(o => o.Items)
            .Select(i => new { i.OrderId, i.LineNo, i.ProductId, i.Color, i.Width, i.Height, i.Qty }).ToListAsync(cancellationToken);
        var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.NameEn }).ToDictionaryAsync(p => p.Id, cancellationToken);
        var colors = (await master.GetLookupsAsync(LookupKinds.DoorColor, cancellationToken)).ToDictionary(c => c.Code, c => arabic ? c.Ar : c.En, StringComparer.Ordinal);
        var units = (await db.DoorUnits.AsNoTracking().Where(u => orderIds.Contains(u.OrderId) && u.Active)
                .OrderBy(u => u.LineNo).ThenBy(u => u.UnitNo).Select(u => new { u.OrderId, u.LineNo, u.Code }).ToListAsync(cancellationToken))
            .ToLookup(u => (u.OrderId, (int)u.LineNo), u => u.Code);

        var byId = jobs.ToDictionary(j => j.Id);
        return [.. jobIds.Where(byId.ContainsKey).Select(id =>
        {
            var j = byId[id];
            var team = teams.GetValueOrDefault(j.TeamId);
            var doors = lines.Where(l => l.OrderId == j.OrderId).OrderBy(l => l.LineNo).Select(l => new JobCardDoor(
                l.LineNo,
                products.TryGetValue(l.ProductId, out var p) ? (arabic ? p.Name : p.NameEn) : "—",
                l.Color is { } color ? colors.GetValueOrDefault(color, color) : null,
                l.Width is { } w && l.Height is { } h ? string.Create(CultureInfo.InvariantCulture, $"{w} × {h}") : null,
                l.Qty,
                [.. units[(j.OrderId, l.LineNo)]])).ToList();
            return new JobCardDocument(
                language, j.Id, j.No, j.Kind, j.Status, j.JobDate, j.Window, j.Customer, string.IsNullOrWhiteSpace(j.Phone) ? null : j.Phone, j.Address,
                team is null ? "—" : arabic ? team.Name : team.NameEn ?? team.Name,
                team is null ? [] : [.. team.Members.OrderBy(m => m.Position).Select(m => m.Name)],
                j.Notes, j.OrderNotes, doors, links.TechJob(j.Id), company, contact);
        })];
    }
}
