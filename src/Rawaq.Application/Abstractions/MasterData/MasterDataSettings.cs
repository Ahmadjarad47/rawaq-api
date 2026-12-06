using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Abstractions.MasterData;

/// <summary>The settings document without its version (the public bundle and <see cref="IMasterDataReader"/>).</summary>
public sealed record MasterDataSettings(
    SizeLimits Sizes,
    IReadOnlyList<SizePreset> Presets,
    ContactInfo Contact,
    ProductionSettings Production);
