namespace Rawaq.Application.Features.Insights.Quality.Common;

/// <summary>R12 (the front end <c>defectsByItem</c>): the failed checks of one check item and its share of the most frequent one.</summary>
public sealed record ParetoRowResponse(string ItemCode, string Ar, string En, string? Category, int Count, int Pct);
