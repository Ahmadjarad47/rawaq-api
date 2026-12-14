using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>
/// A service visit as the technician app shows it (spec 17 R8): the ticket, the order site with a map link, the contact, the door, the warranty, the resolution, the photos, the customer signature,
/// whether it can be completed and the field notes. <c>Version</c> is the ETag of the ticket.
/// </summary>
public sealed record TechVisitResponse(
    Guid Id,
    string No,
    ServiceTicketStatus Status,
    DateOnly Date,
    JobWindow Window,
    string Address,
    string? MapUrl,
    string Description,
    bool InWarranty,
    decimal? ChargeAmount,
    string? ResolutionNote,
    DateTimeOffset? DoneAt,
    uint Version,
    Guid OrderId,
    string OrderNo,
    TechTeamRef Team,
    TechCustomer Customer,
    TechVisitDoor? Door,
    int Photos,
    TechSignature? Signature,
    bool CanComplete,
    IReadOnlyList<FieldNoteResponse> FieldNotes);
