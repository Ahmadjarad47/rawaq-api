namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

/// <summary>The BOM of one active product for the engine (R6): the product size it was written for, the minutes of each stage and the lines of the active items.</summary>
public sealed record EtaBomResponse(int RefWidth, int RefHeight, StationValuesResponse Minutes, IReadOnlyList<EtaBomLineResponse> Lines);
