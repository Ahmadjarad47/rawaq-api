using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>
/// Everything the QR job card prints (spec 16 section 6.1); the renderer decides nothing. There are no prices. <c>QrUrl</c> opens the job in the technician app
/// (<c>{PublicSite:BaseUrl}/tech/jobs/{jobId}</c>) and is the only thing the code carries.
/// </summary>
public sealed record JobCardDocument(
    DocumentLanguage Language,
    Guid JobId,
    string OrderNo,
    TeamKind Kind,
    JobStatus Status,
    DateOnly Date,
    JobWindow Window,
    string CustomerName,
    string? CustomerPhone,
    string Address,
    string TeamName,
    IReadOnlyList<string> Members,
    string? JobNotes,
    string? OrderNotes,
    IReadOnlyList<JobCardDoor> Doors,
    string QrUrl,
    CompanyInfo Company,
    ContactInfo Contact);
