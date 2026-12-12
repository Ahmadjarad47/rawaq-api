using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateReviews;

/// <summary>R15 (part 25): whether requests go out, the delay days (0 to 14), the days a link works (7 to 180) and the Google review link (https, up to 300, optional). If-Match on the settings document.</summary>
public sealed record UpdateReviewsCommand(ReviewSettings Reviews, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
