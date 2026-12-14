using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Files;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>Reads a service visit as the technician app shows it (spec 17 R8), no tracking. The address is the order site (as the calendar of part 16). The scope is the caller's check.</summary>
internal sealed class TechVisitReader(IApplicationDbContext db, IMasterDataReader master, IAttachments attachments)
{
    public async Task<TechVisitResponse?> LoadAsync(Guid ticketId, Guid me, CancellationToken cancellationToken)
    {
        var row = await (from t in db.ServiceTickets.AsNoTracking()
                         where t.Id == ticketId
                         join o in db.Orders.AsNoTracking() on t.OrderId equals o.Id
                         select new { Ticket = t, o.No, o.Site })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var ticket = row.Ticket;
        var team = ticket.TeamId is { } teamId ? await db.Teams.AsNoTracking().Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == teamId, cancellationToken) : null;
        TechVisitDoor? door = null;
        if (ticket.DoorUnitId is { } unitId && await db.DoorUnits.AsNoTracking().FirstOrDefaultAsync(u => u.Id == unitId, cancellationToken) is { } unit)
        {
            var color = unit.Color is { } code
                ? (await master.GetLookupsAsync(LookupKinds.DoorColor, cancellationToken)).FirstOrDefault(c => c.Code == code)
                : null;
            door = new TechVisitDoor(
                unit.Code, unit.ProductNameAr, unit.ProductNameEn, color?.Ar ?? unit.Color, color?.En ?? unit.Color,
                unit.Width is { } w && unit.Height is { } h ? string.Create(CultureInfo.InvariantCulture, $"{w} × {h}") : null,
                unit.InstalledOn, unit.WarrantyEndsOn);
        }

        var files = await attachments.ListAsync(new AttachmentOwner(AttachmentOwnerType.ServiceTicket, ticket.Id), cancellationToken);
        return new TechVisitResponse(
            ticket.Id, ticket.No, ticket.Status, ticket.VisitDate ?? default, ticket.VisitWindow ?? JobWindow.Am, row.Site, ContactLinks.MapUrl(row.Site), ticket.Description, ticket.InWarranty, ticket.ChargeAmount, ticket.ResolutionNote, ticket.DoneAt,
            ticket.Version, ticket.OrderId, row.No,
            team is null ? new TechTeamRef(ticket.TeamId ?? Guid.Empty, "—", null, []) : new TechTeamRef(team.Id, team.Name, team.NameEn, [.. team.Members.OrderBy(m => m.Position).Select(m => m.Name)]),
            new TechCustomer(ticket.ContactName, ticket.ContactPhone, ContactLinks.WhatsappUrl(ticket.ContactPhone)),
            door,
            files.Count(f => f.Kind == AttachmentKind.Photo),
            TechJobReader.CustomerSignature(files),
            ticket.Status == ServiceTicketStatus.Scheduled,
            await FieldNoteReader.ForTicketAsync(db, ticket.Id, me, cancellationToken));
    }
}
