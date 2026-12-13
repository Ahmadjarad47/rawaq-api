using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.RotateDoorUnitToken;

/// <summary>R17: gives the door a new public token (If-Match); the old one stops working at once. The answer is the new public URL. The audit log gets a <c>rotate-token</c> line (the token itself is never written to it).</summary>
public sealed record RotateDoorUnitTokenCommand(Guid Id, uint ExpectedVersion) : ICommand<RotatedDoorToken>, ITransactionalCommand;
