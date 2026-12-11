using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateAftersales;

/// <summary>R4 (part 19): the default warranty months (0 to 120) and the months between maintenance reminders (0 to 60, 0 is off), If-Match on the settings document.</summary>
public sealed record UpdateAftersalesCommand(AftersalesSettings Aftersales, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
