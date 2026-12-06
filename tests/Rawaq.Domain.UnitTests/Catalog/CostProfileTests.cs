using Rawaq.Domain.Catalog;

namespace Rawaq.Domain.UnitTests.Catalog;

/// <summary>R9: cost profile rules and the derived unit cost, profit and margin.</summary>
public sealed class CostProfileTests
{
    [Fact]
    public void The_unit_cost_is_material_plus_labour_times_one_plus_overhead()
    {
        var profile = CostProfile.Create(Guid.NewGuid(), new(10m, 5m, 8m)).Value;

        Assert.Equal(16.2m, profile.UnitCost);
        Assert.Equal(16.2m, CostProfile.UnitCostOf(10m, 5m, 8m));
        Assert.Equal(15.876m, CostProfile.UnitCostOf(10.5m, 4.2m, 8m));
        Assert.Equal(0m, CostProfile.UnitCostOf(0m, 0m, 500m));
    }

    [Fact]
    public void The_profile_is_keyed_by_the_product()
    {
        var productId = Guid.NewGuid();

        var profile = CostProfile.Create(productId, new(1m, 1m, 0m)).Value;

        Assert.Equal(productId, profile.Id);
        Assert.Equal(productId, profile.ProductId);
    }

    [Fact]
    public void The_margin_is_the_profit_as_a_percentage_of_the_price_and_zero_without_a_price()
    {
        Assert.Equal(57.37m, CostProfile.MarginPct(38m, 16.2m));
        Assert.Equal(0m, CostProfile.MarginPct(0m, 5m));
        Assert.Equal(-50m, CostProfile.MarginPct(10m, 15m));
        Assert.Equal(25m, CostProfile.LowMarginPct);
    }

    [Fact]
    public void R9_each_failed_field_is_named()
    {
        Assert.Equal(["material"], CostProfile.FailedRules(new(-1m, 0m, 0m)));
        Assert.Equal(["labor"], CostProfile.FailedRules(new(0m, -0.001m, 0m)));
        Assert.Equal(["overhead"], CostProfile.FailedRules(new(0m, 0m, 500.01m)));
        Assert.Equal(["overhead"], CostProfile.FailedRules(new(0m, 0m, -1m)));
        Assert.Equal(["material", "labor", "overhead"], CostProfile.FailedRules(new(1.0005m, 1.0005m, 1.005m)));
        Assert.Empty(CostProfile.FailedRules(new(0m, 0m, 500m)));
        Assert.Empty(CostProfile.FailedRules(new(999_999_999.999m, 0m, 0m)));
    }

    [Fact]
    public void An_invalid_draft_is_refused_with_its_rules_and_changes_nothing()
    {
        var profile = CostProfile.Create(Guid.NewGuid(), new(10m, 5m, 8m)).Value;

        var result = profile.Update(new(-1m, 5m, 8m));

        Assert.Equal("CostProfile.Invalid", result.Error.Code);
        Assert.Equal("material", Assert.Single((IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!));
        Assert.Equal(10m, profile.MaterialCost);
    }
}
