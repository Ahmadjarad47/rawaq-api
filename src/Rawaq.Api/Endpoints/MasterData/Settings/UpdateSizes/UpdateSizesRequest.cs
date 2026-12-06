using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateSizes;

/// <summary>Limits in centimetres and the ready-made sizes (0 to 20, each inside the limits).</summary>
public sealed record UpdateSizesRequest(SizeLimits? Sizes, IReadOnlyList<SizePreset>? Presets);
