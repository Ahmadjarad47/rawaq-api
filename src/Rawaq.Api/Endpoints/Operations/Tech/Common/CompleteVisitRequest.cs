namespace Rawaq.Api.Endpoints.Operations.Tech.Common;

/// <summary>The body of a visit completion: what was done (3 to 500 characters) and the amount of a paid visit (optional).</summary>
public sealed record CompleteVisitRequest(string? ResolutionNote, decimal? ChargeAmount);
