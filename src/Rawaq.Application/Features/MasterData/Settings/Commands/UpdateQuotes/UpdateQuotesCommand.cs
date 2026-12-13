using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateQuotes;

/// <summary>R16 (part 22): the validity and follow-up days of new quotes, the expiring window and the reminder limit (If-Match on the settings document). Existing quotes are not touched.</summary>
public sealed record UpdateQuotesCommand(QuoteSettings Quotes, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
