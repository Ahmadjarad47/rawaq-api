using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdatePlanning;

/// <summary>R1 (part 12): sets the delivery-date planning numbers (the settings tag <c>eta</c> is invalidated through the ChangeMap).</summary>
public sealed record UpdatePlanningCommand(PlanningSettings Planning, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
