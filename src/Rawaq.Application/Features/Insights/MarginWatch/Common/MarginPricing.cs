using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>
/// The pure arithmetic of the margin watch (spec 23 R3, R4, R6): which BOM lines a door uses for its colour, how much each costs for its size, and the margin. No database: the loader brings the data.
/// </summary>
internal static class MarginPricing
{
    /// <summary>R4: a line without a colour always counts (weight 1); with the door's colour only the lines of that colour count (weight 1); a door with no colour, or a colour that has no lines of its own, averages the coloured lines over the product's colours (weight 1 / colour count, the same as part 12).</summary>
    public static IEnumerable<(MarginBomLine Line, decimal Weight)> Applicable(IReadOnlyList<MarginBomLine> lines, string? color, int colorCount)
    {
        var own = !string.IsNullOrWhiteSpace(color) && lines.Any(l => l.Color == color);
        var averageWeight = colorCount <= 0 ? 1m : 1m / colorCount;
        foreach (var line in lines)
        {
            if (line.Color is null)
            {
                yield return (line, 1m);
            }
            else if (own)
            {
                if (line.Color == color)
                {
                    yield return (line, 1m);
                }
            }
            else
            {
                yield return (line, averageWeight);
            }
        }
    }

    /// <summary>R4: the size factor of a line that scales with the area, <c>(w x h) / (refW x refH)</c>; 1 when the door has no size or the product has none.</summary>
    public static decimal AreaFactor(int? width, int? height, int refWidth, int refHeight) =>
        width is > 0 && height is > 0 && refWidth > 0 && refHeight > 0 ? (decimal)width.Value * height.Value / ((decimal)refWidth * refHeight) : 1m;

    /// <summary>The quantity of a line for one door (with the waste) after the size factor.</summary>
    public static decimal LineQty(MarginBomLine line, decimal areaFactor) =>
        BomCosting.QtyWithWaste(line.ScalesWithArea ? line.QtyPerDoor * areaFactor : line.QtyPerDoor, line.WastePct);

    /// <summary>R4: the material cost of one door, the lines costed as <see cref="BomCosting.LineCost"/> does (<paramref name="costOf"/> gives the cost of an item, so the same door can be costed at yesterday's prices).</summary>
    public static decimal MaterialCost(IReadOnlyList<MarginBomLine> lines, string? color, int colorCount, decimal areaFactor, Func<MarginBomLine, decimal> costOf) =>
        decimal.Round(
            Applicable(lines, color, colorCount).Sum(a =>
                decimal.Round(LineQty(a.Line, areaFactor) * costOf(a.Line), 3, MidpointRounding.AwayFromZero) * a.Weight),
            3,
            MidpointRounding.AwayFromZero);

    /// <summary>R3: the cost of one door from its material cost and the product's labour and overhead.</summary>
    public static decimal UnitCost(decimal material, MarginProductInfo? product) =>
        CostProfile.UnitCostOf(material, product?.LaborCost ?? 0m, product?.OverheadPct ?? 0m);

    /// <summary>The shortfall of a line in dinars: what its cost is above the cost that gives exactly the limit margin, for all its doors (never negative).</summary>
    public static decimal Loss(decimal price, decimal unitCost, int qty, decimal minMargin) =>
        Math.Max(0m, decimal.Round((unitCost - (price * (1m - (minMargin / 100m)))) * qty, 3, MidpointRounding.AwayFromZero));
}
