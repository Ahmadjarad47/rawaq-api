using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetDaySheetPdf;

/// <summary>
/// The day sheet of a team (spec 16 R15): its jobs of <c>Date</c> but the failed ones, by window then order number, and its service visits when <c>VisitsVisible</c> (aftersales.view); a route summary page
/// then a job card per job. An empty day is the summary page alone. File <c>day-sheet-{yyyy-MM-dd}.pdf</c>; generated on every request.
/// </summary>
public sealed record GetDaySheetPdfQuery(Guid TeamId, DateOnly Date, string? Lang, bool VisitsVisible) : IQuery<PdfFile>;
