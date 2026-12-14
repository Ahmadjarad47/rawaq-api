using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>
/// A job as the technician app shows it (spec 17 R4): the job and its order, the customer to call, the address with a map link, the team, the doors, the photos count, the signature state
/// (<c>SignatureRequired</c> from the settings of spec 15, <c>Signature</c> the live customer one), the statuses it may move to (spec 08 R17) and the field notes, newest first. <c>Version</c> is the ETag.
/// </summary>
public sealed record TechJobResponse(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    TeamKind Kind,
    JobStatus Status,
    DateOnly Date,
    JobWindow Window,
    string Address,
    string? MapUrl,
    string? Notes,
    string? OrderNotes,
    DateTimeOffset? CompletedAt,
    uint Version,
    TechTeamRef Team,
    TechCustomer Customer,
    IReadOnlyList<TechDoor> Doors,
    int DoorCount,
    int Photos,
    bool SignatureRequired,
    TechSignature? Signature,
    IReadOnlyList<JobStatus> AllowedStatuses,
    IReadOnlyList<FieldNoteResponse> FieldNotes);
