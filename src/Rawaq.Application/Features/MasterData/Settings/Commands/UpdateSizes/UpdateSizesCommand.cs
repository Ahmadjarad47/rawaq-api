using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateSizes;

/// <summary>R9: sets the size limits and the ready-made sizes.</summary>
public sealed record UpdateSizesCommand(SizeLimits Sizes, IReadOnlyList<SizePreset> Presets, uint ExpectedVersion)
    : ICommand<SettingsResponse>, ITransactionalCommand;
