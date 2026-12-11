using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>
/// Everything the margin watch needs, loaded with three reads (the watched lines, the BOM lines and products, the cost changes of the window) so no line costs a query of its own (S23.19).
/// <see cref="Evaluate"/> costs every watched line (R3 to R8), at today's prices or with some items at other prices (to ask "what was the margin before this change").
/// </summary>
internal sealed class MarginWatchData(
    MarginSettings settings,
    IReadOnlyList<MarginLineInput> inputs,
    IReadOnlyDictionary<Guid, MarginProductInfo> products,
    IReadOnlyDictionary<Guid, IReadOnlyList<MarginBomLine>> boms,
    IReadOnlyList<CostChange> changes)
{
    private static readonly IReadOnlyList<MarginBomLine> NoLines = [];

    private readonly IReadOnlyList<MarginLineInput> _inputs = inputs;

    /// <summary>For each item changed inside the window: its cost before the first change, and the last change (R7, R8).</summary>
    private readonly Dictionary<Guid, (decimal Before, CostChange Last)> _window = changes
        .GroupBy(c => c.StockItemId)
        .ToDictionary(g => g.Key, g => (g.OrderBy(c => c.ChangedAt).First().OldCost, g.OrderBy(c => c.ChangedAt).Last()));

    public MarginSettings Settings => settings;

    /// <summary>R5: the watched lines that have no cost at all (no BOM lines and no cost profile).</summary>
    public int Uncosted => _inputs.Count(i => !IsCosted(i.ProductId));

    /// <summary>R3 to R8: every costed line with its margin; <paramref name="costOverride"/> gives another cost for some items (null keeps today's); the drivers and the margin before are worked out only when <paramref name="withDrivers"/>.</summary>
    public IReadOnlyList<MarginLine> Evaluate(Func<Guid, decimal?>? costOverride = null, bool withDrivers = true)
    {
        var lines = new List<MarginLine>(_inputs.Count);
        foreach (var input in _inputs)
        {
            if (!IsCosted(input.ProductId))
            {
                continue;
            }

            var product = products.GetValueOrDefault(input.ProductId);
            var bom = boms.GetValueOrDefault(input.ProductId) ?? NoLines;
            var factor = MarginPricing.AreaFactor(input.Width, input.Height, product?.Width ?? 0, product?.Height ?? 0);
            var colors = product?.ColorCount ?? 0;

            decimal Material(Func<MarginBomLine, decimal> costOf) =>
                bom.Count > 0 ? MarginPricing.MaterialCost(bom, input.Color, colors, factor, costOf) : product!.MaterialCost!.Value;

            var material = Material(l => costOverride?.Invoke(l.StockItemId) ?? l.Cost);
            var unitCost = MarginPricing.UnitCost(material, product);
            var margin = CostProfile.MarginPct(input.Price, unitCost);
            var below = input.Price <= 0 || margin < settings.MinMarginPercent;

            var marginBefore = margin;
            List<MarginDriverResponse> drivers = [];
            if (withDrivers && below)
            {
                if (bom.Count > 0 && _window.Count > 0)
                {
                    var before = Material(l => _window.TryGetValue(l.StockItemId, out var w) ? w.Before : l.Cost);
                    marginBefore = CostProfile.MarginPct(input.Price, MarginPricing.UnitCost(before, product));
                    drivers = DriversOf(bom, input.Color, colors, factor);
                }
            }

            var row = new MarginWatchRow(
                input.Kind, input.DocId, input.DocNo, input.LineId, input.LineNo, input.CustomerName, input.ProductId, input.ProductName, input.Color, input.Width, input.Height,
                input.Qty, input.Price, unitCost, margin, marginBefore, settings.MinMarginPercent, MarginPricing.Loss(input.Price, unitCost, input.Qty, settings.MinMarginPercent),
                drivers.Count > 0 ? MarginWatchKinds.ReasonMaterials : MarginWatchKinds.ReasonPrice, drivers, input.Status, input.Stage, input.DocAt);
            lines.Add(new MarginLine(row, below));
        }

        return lines;
    }

    /// <summary>R7: the items of the door whose price rose inside the window, the biggest effect on the door's cost first (at most three).</summary>
    private List<MarginDriverResponse> DriversOf(IReadOnlyList<MarginBomLine> bom, string? color, int colors, decimal factor) =>
        [.. MarginPricing.Applicable(bom, color, colors)
            .Where(a => _window.ContainsKey(a.Line.StockItemId))
            .GroupBy(a => a.Line.StockItemId)
            .Select(g =>
            {
                var (before, last) = _window[g.Key];
                var impact = decimal.Round(g.Sum(a => a.Weight * MarginPricing.LineQty(a.Line, factor)) * (last.NewCost - before), 3, MidpointRounding.AwayFromZero);
                var first = g.First().Line;
                return new MarginDriverResponse(
                    g.Key, first.ItemName, first.Unit, before, last.NewCost, last.ChangedAt, SourceText(last.Source), last.SourceRef, impact);
            })
            .Where(d => d.ImpactPerDoor > 0)
            .OrderByDescending(d => d.ImpactPerDoor)
            .ThenBy(d => d.Name, StringComparer.Ordinal)
            .Take(MarginWatchKinds.MaxDrivers)];

    private bool IsCosted(Guid productId) => boms.TryGetValue(productId, out var bom) && bom.Count > 0 || products.GetValueOrDefault(productId)?.MaterialCost is not null;

    private static string SourceText(CostChangeSource source) => source switch
    {
        CostChangeSource.PoReceive => "po-receive",
        CostChangeSource.Import => "import",
        _ => "manual",
    };
}
