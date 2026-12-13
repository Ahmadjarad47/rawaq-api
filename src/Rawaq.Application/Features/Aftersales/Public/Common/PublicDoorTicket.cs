using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>The live service ticket of a door on the public page: its number, status and (when scheduled) the visit day and half.</summary>
public sealed record PublicDoorTicket(string No, ServiceTicketStatus Status, DateOnly? VisitDate, JobWindow? VisitWindow);
