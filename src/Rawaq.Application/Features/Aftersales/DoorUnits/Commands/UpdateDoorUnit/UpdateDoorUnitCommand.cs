using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.UpdateDoorUnit;

/// <summary>R16: corrects the install day, the warranty months and the next maintenance day of a door unit (If-Match); the end of the warranty is worked out again. <c>DoorUnit.Invalid</c> (400) with <c>failedRules</c>.</summary>
public sealed record UpdateDoorUnitCommand(Guid Id, DateOnly? InstalledOn, int? WarrantyMonths, DateOnly? NextMaintenanceOn, uint ExpectedVersion) : ICommand<DoorUnitResponse>, ITransactionalCommand;
