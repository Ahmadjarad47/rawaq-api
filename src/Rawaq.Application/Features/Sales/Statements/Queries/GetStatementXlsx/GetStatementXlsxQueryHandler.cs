using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Sales.Statements.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Statements.Queries.GetStatementXlsx;

internal sealed class GetStatementXlsxQueryHandler(IApplicationDbContext db, IClock clock, IUserContext user, IWorkbookWriter workbook)
    : IQueryHandler<GetStatementXlsxQuery, ExportFile>
{
    public async ValueTask<Result<ExportFile>> Handle(GetStatementXlsxQuery query, CancellationToken cancellationToken)
    {
        var loaded = await StatementDocumentLoader.LoadAsync(db, query.Filter, DocumentLanguage.Ar, clock.Today, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var document = loaded.Value;
        var info = new WorkbookInfo(document.Company.NameAr, user.UserName ?? string.Empty, clock.UtcNow);
        return new ExportFile(
            StatementDocumentLoader.BaseName(document.Customer.Id, document.Customer.Name, clock.Today) + ".xlsx", ExportFormats.XlsxContentType, workbook.WriteStatement(document, info));
    }
}
