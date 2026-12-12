using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateCommission;

/// <summary>R13 (part 24): the commission per done job of a delivery team and of an installation team (0 to 999.999, three decimals; 0 is off), If-Match on the settings document. <c>Settings.CommissionInvalid</c> lists <c>delivery</c> and <c>installation</c>.</summary>
public sealed record UpdateCommissionCommand(CommissionSettings Commission, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
