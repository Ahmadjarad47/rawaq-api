using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateProduction;

/// <summary>R10: sets the working days and hours per day (the settings tag <c>eta</c> is invalidated through the ChangeMap).</summary>
public sealed record UpdateProductionCommand(ProductionSettings Production, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
