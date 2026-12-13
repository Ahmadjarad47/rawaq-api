using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnitById;

/// <summary>One door unit with its public URL and its latest service tickets, and its version (the ETag). Not cached: the warranty flag depends on today and the tickets on other writes.</summary>
public sealed record GetDoorUnitByIdQuery(Guid Id) : IQuery<DoorUnitResponse>;
