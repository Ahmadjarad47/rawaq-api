using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateMessaging;

/// <summary>R21 (part 18): the hour of the daily tasks, the morning digest and the language of customer messages (If-Match on the settings document).</summary>
public sealed record UpdateMessagingCommand(MessagingSettings Messaging, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
