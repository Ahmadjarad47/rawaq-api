namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

/// <summary>One number per production step (the ETA engine <c>Record&lt;Station, number&gt;</c>).</summary>
public sealed record StationValuesResponse(decimal Cutting, decimal Assembly, decimal Finishing, decimal Packing);
