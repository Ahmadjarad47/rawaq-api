using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>Part 12: R1 (planning numbers), R2 (stock lead days) and R3 (BOM line colours).</summary>
public sealed class PlanningSettingsTests
{
    private static AppSettings Seeded() => AppSettings.Create(
        new SizeLimits(60, 120, 180, 260), [], new("+965 2290 0000", "96522900000", "sales@rawaq-kuwait.example"), new([0, 1, 2, 3, 4], 8m)).Value;

    [Fact]
    public void The_defaults_are_the_engine_constants_and_pass_every_rule()
    {
        var settings = Seeded();

        Assert.Equal(new PlanningSettings(100m, 0, 0m, 0m, 1, 30, 2, 0, 5), settings.Planning);
        Assert.Empty(AppSettings.FailedPlanningRules(settings.Planning));
    }

    [Theory]
    [InlineData(49.99, "efficiency")]
    [InlineData(100.01, "efficiency")]
    [InlineData(80.123, "efficiency")]
    public void R1_efficiency_is_50_to_100_with_two_decimals(double value, string rule) =>
        Assert.Equal([rule], AppSettings.FailedPlanningRules(PlanningSettings.Defaults with { EfficiencyPct = (decimal)value }));

    [Fact]
    public void R1_each_number_reports_its_own_rule()
    {
        var d = PlanningSettings.Defaults;

        Assert.Equal(["rework"], AppSettings.FailedPlanningRules(d with { ReworkPct = 50.5m }));
        Assert.Equal(["rework"], AppSettings.FailedPlanningRules(d with { ReworkPct = -1m }));
        Assert.Equal(["wait"], AppSettings.FailedPlanningRules(d with { WaitHours = 240.01m }));
        Assert.Equal(["setup"], AppSettings.FailedPlanningRules(d with { SetupMinutesPerOrder = 1441 }));
        Assert.Equal(["delivery", "bigOrderDelivery"], AppSettings.FailedPlanningRules(d with { DeliveryDays = 31, BigOrderDeliveryDays = 31 }));
        Assert.Equal(["bigOrderDoors"], AppSettings.FailedPlanningRules(d with { BigOrderDoors = 0 }));
        Assert.Equal(["bigOrderDoors"], AppSettings.FailedPlanningRules(d with { BigOrderDoors = 10001 }));
        Assert.Equal(["minLead"], AppSettings.FailedPlanningRules(d with { MinLeadDays = 121 }));
        Assert.Equal(["supplierLead"], AppSettings.FailedPlanningRules(d with { DefaultSupplierLeadDays = 366 }));
    }

    [Fact]
    public void R1_the_big_order_delivery_is_not_below_the_delivery_days_and_at_most_30()
    {
        var d = PlanningSettings.Defaults;

        Assert.Equal(["bigOrderDelivery"], AppSettings.FailedPlanningRules(d with { DeliveryDays = 3, BigOrderDeliveryDays = 2 }));
        Assert.Equal(["bigOrderDelivery"], AppSettings.FailedPlanningRules(d with { BigOrderDeliveryDays = 31 }));
        Assert.Empty(AppSettings.FailedPlanningRules(d with { DeliveryDays = 2, BigOrderDeliveryDays = 2 }));
        Assert.Empty(AppSettings.FailedPlanningRules(d with { DeliveryDays = 0, BigOrderDeliveryDays = 30, MinLeadDays = 120, DefaultSupplierLeadDays = 365 }));
    }

    [Fact]
    public void A_valid_update_replaces_the_numbers_and_an_invalid_one_changes_nothing()
    {
        var settings = Seeded();
        var next = new PlanningSettings(85.5m, 20, 4.25m, 3m, 2, 40, 4, 1, 7);

        Assert.True(settings.UpdatePlanning(next).IsSuccess);
        var failed = settings.UpdatePlanning(next with { EfficiencyPct = 10m, MinLeadDays = 500 });

        Assert.Equal(next, settings.Planning);
        Assert.Equal("Settings.PlanningInvalid", failed.Error.Code);
    }

    [Fact]
    public void R2_lead_days_are_0_to_365_or_null()
    {
        StockItemDraft Draft(int? lead) => new("صنف", "profile", "متر", 1m, 1m, null, null, true, lead);

        Assert.True(StockItem.Create(Draft(null)).IsSuccess);
        Assert.Equal(0, StockItem.Create(Draft(0)).Value.LeadDays);
        Assert.Equal(365, StockItem.Create(Draft(365)).Value.LeadDays);
        Assert.Equal(StockItemErrors.LeadDaysInvalid, StockItem.Create(Draft(400)).Error);
        Assert.Equal(StockItemErrors.LeadDaysInvalid, StockItem.Create(Draft(-1)).Error);
    }

    [Fact]
    public void R3_the_same_item_may_repeat_with_different_colours_but_not_with_the_same_one()
    {
        var item = Guid.CreateVersion7();
        var minutes = new ProcessMinutes(1, 1, 1, 1);
        BomDraft Draft(params BomLineDraft[] lines) => new(lines, minutes);

        Assert.True(Bom.Validate(Draft(new(item, 1m, 0m, "white"), new(item, 1m, 0m, "oak"))).IsSuccess);
        Assert.True(Bom.Validate(Draft(new(item, 1m, 0m), new(item, 1m, 0m, "oak"))).IsSuccess);
        Assert.Equal(BomErrors.DuplicateItem, Bom.Validate(Draft(new(item, 1m, 0m, "white"), new(item, 2m, 0m, " white "))).Error);
        Assert.Equal(BomErrors.DuplicateItem, Bom.Validate(Draft(new(item, 1m, 0m), new(item, 2m, 0m, "  "))).Error);
        Assert.Equal(BomErrors.ColorInvalid, Bom.Validate(Draft(new BomLineDraft(item, 1m, 0m, new string('x', 41)))).Error);
    }

    [Fact]
    public void R3_the_line_keeps_its_trimmed_colour_and_area_flag()
    {
        var item = Guid.CreateVersion7();
        var bom = Bom.Create(Guid.CreateVersion7(), new BomDraft([new(item, 1m, 0m, " white ", true), new(item, 1m, 0m)], new ProcessMinutes(1, 1, 1, 1))).Value;

        var lines = bom.Lines.OrderBy(l => l.LineNo).ToList();

        Assert.Equal("white", lines[0].Color);
        Assert.True(lines[0].ScalesWithArea);
        Assert.Null(lines[1].Color);
        Assert.False(lines[1].ScalesWithArea);
    }
}
