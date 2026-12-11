namespace Rawaq.Api.Endpoints.Sales.Projects.Common;

/// <summary>The body of the handover: the date (not in the future).</summary>
public sealed record HandoverRequest(DateOnly? On);
