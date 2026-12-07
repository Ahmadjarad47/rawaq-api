namespace Rawaq.Application.Features.Insights.Quality.Common;

/// <summary>R11 (the front end <c>qualityKpis</c>): the first-pass yield is the whole percentage of orders whose first inspection passed.</summary>
public sealed record QualityKpisResponse(int Total, int FirstPassYield, int Rejects, int Reworks, int Passes);
