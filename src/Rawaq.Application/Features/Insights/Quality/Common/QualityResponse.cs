namespace Rawaq.Application.Features.Insights.Quality.Common;

public sealed record QualityResponse(QualityKpisResponse Kpis, IReadOnlyList<ParetoRowResponse> Pareto);
