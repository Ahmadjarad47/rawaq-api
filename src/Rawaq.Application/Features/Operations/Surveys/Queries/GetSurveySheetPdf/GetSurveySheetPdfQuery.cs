using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveySheetPdf;

/// <summary>
/// The survey sheet PDF (permission quotes.view, <c>lang</c> ar or en, R19): any status but cancelled (<c>Survey.Cancelled</c>, R18); a draft carries the gray "draft" mark and a converted one the
/// badge of its quote. File name <c>SRV-YYYY-NNNNN.pdf</c>. Generated on every request, never cached.
/// </summary>
public sealed record GetSurveySheetPdfQuery(Guid Id, string? Lang) : IQuery<PdfFile>;
