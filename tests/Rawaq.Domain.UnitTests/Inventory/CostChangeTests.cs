using Rawaq.Domain.Inventory;

namespace Rawaq.Domain.UnitTests.Inventory;

/// <summary>R9 and R10 (part 23): a cost change is recorded only when the cost really changed.</summary>
public sealed class CostChangeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void R9_a_changed_cost_makes_a_row_with_the_old_and_new_values_the_source_and_the_user()
    {
        var item = Guid.CreateVersion7();
        var user = Guid.CreateVersion7();

        var change = CostChange.Record(item, 2.000m, 2.500m, CostChangeSource.Manual, null, null, Now, user);

        Assert.NotNull(change);
        Assert.Equal(item, change.StockItemId);
        Assert.Equal(2.000m, change.OldCost);
        Assert.Equal(2.500m, change.NewCost);
        Assert.Equal(CostChangeSource.Manual, change.Source);
        Assert.Equal(user, change.ChangedBy);
        Assert.Equal(Now, change.ChangedAt);
        Assert.Equal(25m, change.ChangePct);
    }

    [Fact]
    public void R9_the_same_cost_makes_no_row() =>
        Assert.Null(CostChange.Record(Guid.CreateVersion7(), 2.000m, 2.000m, CostChangeSource.Manual, null, null, Now, null));

    [Fact]
    public void R10_a_receipt_keeps_the_order_and_its_number()
    {
        var po = Guid.CreateVersion7();

        var change = CostChange.Record(Guid.CreateVersion7(), 1.4m, 1.652m, CostChangeSource.PoReceive, po, "  PO-0007 ", Now, null);

        Assert.NotNull(change);
        Assert.Equal(po, change.SourceId);
        Assert.Equal("PO-0007", change.SourceRef);
    }

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(1.4, 1.652, 18)]
    [InlineData(10, 9.5, -5)]
    public void The_change_percentage_is_of_the_old_cost_and_zero_when_the_old_cost_was_zero(double oldCost, double newCost, double pct) =>
        Assert.Equal((decimal)pct, CostChange.ChangePctOf((decimal)oldCost, (decimal)newCost));

    [Fact]
    public void SetCost_changes_only_the_cost_and_refuses_a_negative_or_too_precise_value()
    {
        var item = StockItem.Create(new StockItemDraft("بروفايل", "profile", "متر", 10m, 1.5m, null, null, true, null)).Value;

        Assert.True(item.SetCost(1.652m).IsSuccess);
        Assert.Equal(1.652m, item.Cost);
        Assert.True(item.SetCost(-1m).IsFailure);
        Assert.True(item.SetCost(1.2345m).IsFailure);
        Assert.Equal(1.652m, item.Cost);
    }
}
