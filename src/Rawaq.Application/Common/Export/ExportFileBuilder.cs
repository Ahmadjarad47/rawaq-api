using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Csv;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Common.Export;

/// <summary>
/// Turns the table of an export into its file: the CSV straight from the rows, the Excel through IWorkbookWriter with the company name, the user and the
/// export time on the title rows. The handlers build the table once and never know the format (spec 13 R9, R12).
/// </summary>
internal sealed class ExportFileBuilder(IApplicationDbContext db, IUserContext user, IClock clock, IWorkbookWriter workbook)
{
    public async Task<ExportFile> BuildAsync(ExportFormat format, string baseName, ExportTable table, CancellationToken cancellationToken)
    {
        if (format == ExportFormat.Csv)
        {
            return new ExportFile(baseName + ".csv", ExportFormats.CsvContentType, CsvBuilder.Build(table));
        }

        var company = await db.AppSettings.AsNoTracking().Select(s => s.CompanyNameAr).FirstOrDefaultAsync(cancellationToken) ?? CompanyInfo.Defaults.NameAr;
        var info = new WorkbookInfo(company, user.UserName ?? string.Empty, clock.UtcNow);
        return new ExportFile(baseName + ".xlsx", ExportFormats.XlsxContentType, workbook.Write(table, info));
    }
}
