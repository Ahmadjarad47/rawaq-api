using Rawaq.Application.Common.Export;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>Export downloads: CSV (<c>text/csv; charset=utf-8</c> with the byte order mark already in the content) or Excel, as an attachment under the file name the query chose.</summary>
public static class ExportResults
{
    public static IResult ToExportResult(this Result<ExportFile> result) =>
        result.IsFailure
            ? result.Error.ToProblem()
            : Results.File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
}
