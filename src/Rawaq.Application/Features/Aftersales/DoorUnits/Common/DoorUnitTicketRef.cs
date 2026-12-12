using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>A recent service ticket of a door, for the door detail.</summary>
public sealed record DoorUnitTicketRef(Guid Id, string No, ServiceTicketStatus Status, bool InWarranty, DateTimeOffset CreatedAt);
