using Rawaq.Application.Common.Csv;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>CSV downloads: <c>text/csv; charset=utf-8</c> with the byte order mark already in the content.</summary>
public static class CsvResults
{
    public static IResult ToCsvResult(this Result<CsvFile> result) =>
        result.IsFailure
            ? result.Error.ToProblem()
            : Results.File(result.Value.Content, "text/csv; charset=utf-8", result.Value.FileName);
}
