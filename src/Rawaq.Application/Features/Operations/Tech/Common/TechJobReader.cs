using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.Files;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>Reads a job as the technician app shows it (spec 17 R4), no tracking, so it also sees what the caller just saved in the same transaction. The scope is the caller's check.</summary>
internal sealed class TechJobReader(IApplicationDbContext db, IMasterDataReader master, IAttachments attachments)
{
    public async Task<TechJobResponse?> LoadAsync(Guid jobId, Guid me, CancellationToken cancellationToken)
    {
        var row = await (from j in db.Jobs.AsNoTracking()
                         where j.Id == jobId
                         join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
                         join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                         select new { Job = j, o.No, OrderNotes = o.Notes, o.DoorCount, Customer = c.Name, c.Phone })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var job = row.Job;
        var team = await db.Teams.AsNoTracking().Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == job.TeamId, cancellationToken);
        var doors = await DoorsAsync(job.OrderId, cancellationToken);

        var owner = new AttachmentOwner(AttachmentOwnerType.Job, job.Id);
        var files = await attachments.ListAsync(owner, cancellationToken);
        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.RequireDeliverySignature, s.RequireInstallationSignature }).FirstAsync(cancellationToken);
        var required = job.Kind == TeamKind.Installation ? settings.RequireInstallationSignature : settings.RequireDeliverySignature;

        var phone = string.IsNullOrWhiteSpace(row.Phone) ? null : row.Phone;
        return new TechJobResponse(
            job.Id, job.OrderId, row.No, job.Kind, job.Status, job.JobDate, job.Window, job.Address, ContactLinks.MapUrl(job.Address), job.Notes, row.OrderNotes, job.CompletedAt, job.Version,
            team is null ? new TechTeamRef(job.TeamId, "—", null, []) : new TechTeamRef(team.Id, team.Name, team.NameEn, [.. team.Members.OrderBy(m => m.Position).Select(m => m.Name)]),
            new TechCustomer(row.Customer, phone, ContactLinks.WhatsappUrl(phone)),
            doors,
            row.DoorCount,
            files.Count(f => f.Kind == AttachmentKind.Photo),
            required,
            CustomerSignature(files),
            [.. Enum.GetValues<JobStatus>().Where(s => JobRules.CanTransition(job.Status, s))],
            await FieldNoteReader.ForJobAsync(db, job.Id, me, cancellationToken));
    }

    /// <summary>The last live customer signature of an owner's attachments.</summary>
    public static TechSignature? CustomerSignature(IReadOnlyList<AttachmentInfo> files) =>
        files.Where(f => f.Kind == AttachmentKind.Signature && f.Signer is { Role: SignerRole.Customer }).OrderByDescending(f => f.CreatedAt)
            .Select(f => new TechSignature(f.Signer!.Name, f.Signer.SignedAt)).FirstOrDefault();

    /// <summary>The order lines in line order with both product and colour names and the door unit codes (spec 19).</summary>
    private async Task<IReadOnlyList<TechDoor>> DoorsAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var lines = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).SelectMany(o => o.Items)
            .Select(i => new { i.LineNo, i.ProductId, i.Color, i.Width, i.Height, i.Qty }).ToListAsync(cancellationToken);
        var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.Name, p.NameEn }).ToDictionaryAsync(p => p.Id, cancellationToken);
        var colors = (await master.GetLookupsAsync(LookupKinds.DoorColor, cancellationToken)).ToDictionary(c => c.Code, StringComparer.Ordinal);
        var units = (await db.DoorUnits.AsNoTracking().Where(u => u.OrderId == orderId && u.Active).OrderBy(u => u.LineNo).ThenBy(u => u.UnitNo)
                .Select(u => new { u.LineNo, u.Code }).ToListAsync(cancellationToken))
            .ToLookup(u => (int)u.LineNo, u => u.Code);

        return [.. lines.OrderBy(l => l.LineNo).Select(l =>
        {
            var product = products.GetValueOrDefault(l.ProductId);
            var color = l.Color is { } code ? colors.GetValueOrDefault(code) : null;
            return new TechDoor(
                l.LineNo,
                product?.Name ?? "—",
                product?.NameEn,
                color?.Ar ?? l.Color,
                color?.En ?? l.Color,
                l.Width is { } w && l.Height is { } h ? string.Create(CultureInfo.InvariantCulture, $"{w} × {h}") : null,
                l.Qty,
                [.. units[l.LineNo]]);
        })];
    }
}
