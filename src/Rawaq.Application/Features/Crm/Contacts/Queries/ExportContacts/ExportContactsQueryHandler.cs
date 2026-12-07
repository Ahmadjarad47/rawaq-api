using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Features.Crm.Contacts.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.ExportContacts;

internal sealed class ExportContactsQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<ExportContactsQuery, CsvFile>
{
    private const int MaxRows = 50_000;

    private static readonly string[] Header = ["name", "phone", "role", "company", "notes"];

    public async ValueTask<Result<CsvFile>> Handle(ExportContactsQuery query, CancellationToken cancellationToken)
    {
        var contacts = await ContactQueries.Filtered(db, query.Q).ByName().Take(MaxRows)
            .Select(c => new { c.Name, c.Phone, c.Role, c.Company, c.Notes })
            .ToListAsync(cancellationToken);

        var rows = contacts.Select(c => (IReadOnlyList<string?>)[c.Name, c.Phone, c.Role, c.Company, c.Notes]);
        return CsvBuilder.Build($"contacts-{clock.Today:yyyy-MM-dd}.csv", Header, rows);
    }
}
