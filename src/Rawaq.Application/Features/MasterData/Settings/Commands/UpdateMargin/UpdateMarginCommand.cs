using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateMargin;

/// <summary>R15 (part 23): the margin limit, the look-back window and whether a purchase order receipt updates the cost (If-Match on the settings document). <c>Settings.MarginInvalid</c> lists <c>min</c> and <c>lookback</c>.</summary>
public sealed record UpdateMarginCommand(MarginSettings Margin, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
