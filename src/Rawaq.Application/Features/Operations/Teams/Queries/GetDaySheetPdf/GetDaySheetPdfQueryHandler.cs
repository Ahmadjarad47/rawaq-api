using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetDaySheetPdf;

internal sealed class GetDaySheetPdfQueryHandler(IApplicationDbContext db, JobCardLoader loader, IDocumentRenderer renderer) : IQueryHandler<GetDaySheetPdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetDaySheetPdfQuery query, CancellationToken cancellationToken)
    {
        if (DocumentLanguages.Parse(query.Lang) is not { IsSuccess: true } parsed)
        {
            return ExportErrors.InvalidLang;
        }

        var language = parsed.Value;
        var team = await db.Teams.AsNoTracking().Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == query.TeamId, cancellationToken);
        if (team is null)
        {
            return TeamErrors.NotFound;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var day = query.Date;
        var jobs = await (from j in db.Jobs.AsNoTracking()
                          where j.TeamId == team.Id && j.JobDate == day && j.Status != JobStatus.Failed
                          join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          select new { j.Id, j.Window, j.Kind, o.No, Customer = c.Name, c.Phone, j.Address, o.DoorCount, j.Notes })
            .ToListAsync(cancellationToken);
        jobs = [.. jobs.OrderBy(j => j.Window).ThenBy(j => j.No, StringComparer.Ordinal)];

        var rows = jobs.Select(j => new DaySheetRow(j.Window, j.Kind == TeamKind.Delivery ? "delivery" : "installation", j.No, j.Customer, j.Phone, j.Address, j.DoorCount, j.Notes)).ToList();
        if (query.VisitsVisible)
        {
            var visits = await (from t in db.ServiceTickets.AsNoTracking()
                                where t.TeamId == team.Id && t.VisitDate == day && (t.Status == ServiceTicketStatus.Scheduled || t.Status == ServiceTicketStatus.Done)
                                join o in db.Orders.AsNoTracking() on t.OrderId equals o.Id
                                select new { t.No, t.VisitWindow, t.ContactName, t.ContactPhone, o.Site, t.Description })
                .ToListAsync(cancellationToken);
            rows.AddRange(visits.Select(v => new DaySheetRow(v.VisitWindow ?? JobWindow.Am, "service", v.No, v.ContactName, v.ContactPhone, v.Site, null, v.Description)));
            rows = [.. rows.OrderBy(r => r.Window).ThenBy(r => r.Kind == "service").ThenBy(r => r.Reference, StringComparer.Ordinal)];
        }

        var cards = await loader.LoadAsync([.. jobs.Select(j => j.Id)], language, settings.Company, settings.Contact, cancellationToken);
        var arabic = language == DocumentLanguage.Ar;
        var document = new DaySheetDocument(
            language, day, arabic ? team.Name : team.NameEn ?? team.Name, team.Kind, [.. team.Members.OrderBy(m => m.Position).Select(m => m.Name)], team.DailyCapacity, rows, cards,
            settings.Company, settings.Contact);
        return new PdfFile($"day-sheet-{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.pdf", renderer.RenderDaySheet(document));
    }
}
