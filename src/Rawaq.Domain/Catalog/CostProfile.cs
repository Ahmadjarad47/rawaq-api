using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog;

/// <summary>What a client sends for a cost profile.</summary>
public sealed record CostProfileDraft(decimal MaterialCost, decimal LaborCost, decimal OverheadPct);

/// <summary>
/// The cost of making one door of a product (<c>catalog.cost_profiles</c>, 1:1 with the product, keyed by the product id): material and
/// labour cost and an overhead percentage. The unit cost, profit and margin are derived, never stored. A profile may exist for an inactive
/// product (historical costs, R15).
/// </summary>
public sealed class CostProfile : AuditableEntity
{
    public const decimal MaxCost = 999_999_999.999m;
    public const decimal MaxOverheadPct = 500m;

    /// <summary>Margin below this percentage is flagged (<c>LOW_MARGIN_PCT</c> of the front end).</summary>
    public const decimal LowMarginPct = 25m;

    private CostProfile()
    {
    }

    private CostProfile(Guid productId)
        : base(productId)
    {
    }

    /// <summary>The product this profile belongs to (the same value as <see cref="Entity.Id"/>).</summary>
    public Guid ProductId => Id;

    public decimal MaterialCost { get; private set; }

    public decimal LaborCost { get; private set; }

    public decimal OverheadPct { get; private set; }

    /// <summary>(material + labour) x (1 + overhead / 100), to three decimals.</summary>
    public decimal UnitCost => UnitCostOf(MaterialCost, LaborCost, OverheadPct);

    public static decimal UnitCostOf(decimal material, decimal labor, decimal overheadPct) =>
        decimal.Round((material + labor) * (1 + overheadPct / 100m), 3);

    /// <summary>The margin as a percentage of the price (0 when the price is not positive), to two decimals.</summary>
    public static decimal MarginPct(decimal price, decimal unitCost) =>
        price > 0 ? decimal.Round((price - unitCost) / price * 100m, 2) : 0m;

    /// <summary>R9: <c>material</c>, <c>labor</c>, <c>overhead</c> name what failed.</summary>
    public static IReadOnlyList<string> FailedRules(CostProfileDraft d)
    {
        var failed = new List<string>();
        if (d.MaterialCost < 0 || d.MaterialCost > MaxCost || decimal.Round(d.MaterialCost, 3) != d.MaterialCost)
        {
            failed.Add("material");
        }

        if (d.LaborCost < 0 || d.LaborCost > MaxCost || decimal.Round(d.LaborCost, 3) != d.LaborCost)
        {
            failed.Add("labor");
        }

        if (d.OverheadPct < 0 || d.OverheadPct > MaxOverheadPct || decimal.Round(d.OverheadPct, 2) != d.OverheadPct)
        {
            failed.Add("overhead");
        }

        return failed;
    }

    public static Result<CostProfile> Create(Guid productId, CostProfileDraft draft)
    {
        var profile = new CostProfile(productId);
        var result = profile.Update(draft);
        return result.IsSuccess ? profile : result.Error;
    }

    public Result Update(CostProfileDraft draft)
    {
        if (FailedRules(draft) is { Count: > 0 } failed)
        {
            return CostProfileErrors.Invalid(failed);
        }

        (MaterialCost, LaborCost, OverheadPct) = (draft.MaterialCost, draft.LaborCost, draft.OverheadPct);
        return Result.Success();
    }
}
