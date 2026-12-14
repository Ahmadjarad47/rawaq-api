using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.ReactivateDoorUnit;

/// <summary>R23: puts an inactive door back in service (If-Match); the reason is cleared. The audit log gets a <c>reactivate</c> line next to the row change.</summary>
public sealed record ReactivateDoorUnitCommand(Guid Id, uint ExpectedVersion) : ICommand<DoorUnitResponse>, ITransactionalCommand;
