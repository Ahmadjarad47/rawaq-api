using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Crm.Contacts.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.ExportContacts;

internal sealed class ExportContactsQueryHandler(IApplicationDbContext db, IClock clock, ExportFileBuilder files) : IQueryHandler<ExportContactsQuery, ExportFile>
{
    private const int MaxRows = 50_000;

    private static readonly ExportColumn[] Columns =
    [
        new("name", "الاسم", ExportColumnType.Text),
        new("phone", "الهاتف", ExportColumnType.Text),
        new("role", "الصفة", ExportColumnType.Text),
        new("company", "الشركة", ExportColumnType.Text),
        new("notes", "ملاحظات", ExportColumnType.Text),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportContactsQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var contacts = await ContactQueries.Filtered(db, query.Q).ByName().Take(MaxRows)
            .Select(c => new { c.Name, c.Phone, c.Role, c.Company, c.Notes })
            .ToListAsync(cancellationToken);

        var rows = contacts.Select(c => (IReadOnlyList<object?>)[c.Name, c.Phone, c.Role, c.Company, c.Notes]).ToList();
        var table = new ExportTable("تقرير جهات الاتصال", ExportFilters.Describe(("بحث", query.Q)), Columns, rows);
        return await files.BuildAsync(format.Value, $"contacts-{clock.Today:yyyy-MM-dd}", table, cancellationToken);
    }
}
