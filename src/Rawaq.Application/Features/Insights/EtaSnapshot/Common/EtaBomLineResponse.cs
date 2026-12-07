namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

/// <summary>One material of a BOM for the engine (R6): the material key (R4), the quantity per door with waste, the colour it is limited to (null = every colour) and whether it scales with the area.</summary>
public sealed record EtaBomLineResponse(string Key, decimal Qty, string? Color, bool ScalesWithArea);
