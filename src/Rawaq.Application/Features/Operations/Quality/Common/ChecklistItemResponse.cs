namespace Rawaq.Application.Features.Operations.Quality.Common;

/// <summary>A check item of the inspection form: the lookup code, the two labels and the defect category.</summary>
public sealed record ChecklistItemResponse(string Code, string Ar, string En, string? Category);
