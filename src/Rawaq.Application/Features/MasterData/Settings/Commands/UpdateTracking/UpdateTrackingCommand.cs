using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateTracking;

/// <summary>Part 27: the order tracking switches (the four customer messages and whether the public page shows the remaining amount). If-Match on the settings document.</summary>
public sealed record UpdateTrackingCommand(TrackingSettings Tracking, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
