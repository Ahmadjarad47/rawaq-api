namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>What the costing needs of a product: its reference size (for the lines that scale with the area), its colour count, its name and the cost profile (null when it has none).</summary>
internal sealed record MarginProductInfo(Guid Id, string Name, int Width, int Height, int ColorCount, decimal? MaterialCost, decimal LaborCost, decimal OverheadPct);
