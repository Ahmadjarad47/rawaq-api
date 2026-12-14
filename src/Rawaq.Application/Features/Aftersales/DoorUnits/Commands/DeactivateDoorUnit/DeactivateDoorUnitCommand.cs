using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.DeactivateDoorUnit;

/// <summary>
/// R22: takes a door out of service (removed or replaced) with a reason of 3 to 200 characters (If-Match). Refused while the door has a live ticket (<c>DoorUnit.HasLiveTicket</c>) or when it is already inactive.
/// The audit log gets a <c>deactivate</c> line next to the row change.
/// </summary>
public sealed record DeactivateDoorUnitCommand(Guid Id, string? Reason, uint ExpectedVersion) : ICommand<DoorUnitResponse>, ITransactionalCommand;
