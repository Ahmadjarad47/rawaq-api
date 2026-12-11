using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>PDF documents: <c>application/pdf</c> shown in the browser (<c>Content-Disposition: inline</c>) under the file name the query chose.</summary>
public static class PdfResults
{
    public static IResult ToPdfResult(this Result<PdfFile> result) =>
        result.IsFailure ? result.Error.ToProblem() : new InlinePdfResult(result.Value);

    private sealed class InlinePdfResult(PdfFile file) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            var response = httpContext.Response;
            response.ContentType = "application/pdf";
            response.ContentLength = file.Content.Length;
            response.Headers.ContentDisposition = $"inline; filename=\"{file.FileName}\"; filename*=UTF-8''{Uri.EscapeDataString(file.FileName)}";
            await response.Body.WriteAsync(file.Content, httpContext.RequestAborted);
        }
    }
}
