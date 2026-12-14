using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobCardPdf;

/// <summary>
/// The QR job card of a job, any status (spec 16 R14): <c>lang</c> <c>ar</c> (default) or <c>en</c>; file <c>job-{orderNo}-{delivery|installation}.pdf</c>. The QR opens the job in the technician app.
/// Generated on every request, never cached.
/// </summary>
public sealed record GetJobCardPdfQuery(Guid Id, string? Lang) : IQuery<PdfFile>;
