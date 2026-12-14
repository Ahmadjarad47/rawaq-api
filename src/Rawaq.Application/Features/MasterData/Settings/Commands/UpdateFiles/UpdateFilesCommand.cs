using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateFiles;

/// <summary>Part 15: whether a done delivery or installation job needs the customer signature, and the photos a customer may add from a public page (0 to 10). If-Match on the settings document.</summary>
public sealed record UpdateFilesCommand(FileSettings Files, uint ExpectedVersion) : ICommand<SettingsResponse>, ITransactionalCommand;
