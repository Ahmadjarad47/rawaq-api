using Rawaq.Domain.Inventory;

namespace Rawaq.Domain.UnitTests.Inventory;

/// <summary>Spec 07 R1 to R5 and the ledger invariant: the balance moves only by posting, and every move carries the signed delta and the balance after it.</summary>
public sealed class StockItemTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static StockItemDraft Draft(string name = " بروفايل ", decimal min = 10m, decimal cost = 1.5m, string? key = null, string? supplier = " مورد ") =>
        new(name, "profile", "متر", min, cost, supplier, key, true);

    private static StockItem Item(decimal qty = 0m)
    {
        var item = StockItem.Create(Draft()).Value;
        if (qty > 0)
        {
            Assert.True(item.Post(StockMoveKind.Adjust, qty, Today, Today, "OPEN", null, StockMoveSource.Opening, null, Now, null, false).IsSuccess);
        }

        return item;
    }

    private static StockPosting Post(StockItem item, StockMoveKind kind, decimal qty, bool clamp = true) =>
        item.Post(kind, qty, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, clamp).Value;

    [Fact]
    public void A_new_item_has_a_zero_balance_and_trimmed_text()
    {
        var item = StockItem.Create(Draft()).Value;

        Assert.Equal(0m, item.Qty);
        Assert.Equal("بروفايل", item.Name);
        Assert.Equal("مورد", item.Supplier);
        Assert.Equal(StockRules.Out, item.Level);
    }

    [Theory]
    [InlineData("", "StockItem.NameInvalid")]
    [InlineData("   ", "StockItem.NameInvalid")]
    public void The_name_is_required(string name, string code) => Assert.Equal(code, StockItem.Create(Draft(name)).Error.Code);

    [Fact]
    public void Limits_of_the_draft_are_checked()
    {
        Assert.Equal("StockItem.NameInvalid", StockItem.Create(Draft(new string('x', 121))).Error.Code);
        Assert.Equal("StockItem.QtyInvalid", StockItem.Create(Draft(min: -1)).Error.Code);
        Assert.Equal("StockItem.QtyInvalid", StockItem.Create(Draft(min: 1.0005m)).Error.Code);
        Assert.Equal("StockItem.CostInvalid", StockItem.Create(Draft(cost: -0.001m)).Error.Code);
        Assert.Equal("StockItem.CostInvalid", StockItem.Create(Draft(cost: 1_000_000m)).Error.Code);
        Assert.Equal("StockItem.SupplierInvalid", StockItem.Create(Draft(supplier: new string('s', 121))).Error.Code);
        Assert.Equal("StockItem.MaterialKeyInvalid", StockItem.Create(Draft(key: "nope")).Error.Code);
        Assert.True(StockItem.Create(Draft(key: "profile_white")).IsSuccess);
    }

    [Fact]
    public void An_empty_supplier_becomes_null_and_an_update_does_not_touch_the_balance()
    {
        var item = Item(50m);

        Assert.True(item.Update(Draft(supplier: "  ", cost: 2m)).IsSuccess);

        Assert.Null(item.Supplier);
        Assert.Equal(2m, item.Cost);
        Assert.Equal(50m, item.Qty);
    }

    [Fact]
    public void R2_in_and_out_need_a_quantity_above_zero_and_adjust_zero_or_more()
    {
        var item = Item(10m);

        Assert.Equal("StockMove.InvalidQty", item.Post(StockMoveKind.In, 0m, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.Equal("StockMove.InvalidQty", item.Post(StockMoveKind.Out, -1m, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.Equal("StockMove.InvalidQty", item.Post(StockMoveKind.Adjust, -1m, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.Equal("StockMove.InvalidQty", item.Post(StockMoveKind.In, 1.0001m, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.True(item.Post(StockMoveKind.Adjust, 0m, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, true).IsSuccess);
        Assert.Equal(0m, item.Qty);
    }

    [Fact]
    public void R2_the_date_may_not_pass_tomorrow_and_the_text_has_limits()
    {
        var item = Item(10m);

        Assert.True(item.Post(StockMoveKind.In, 1m, Today.AddDays(1), Today, null, null, StockMoveSource.Manual, null, Now, null, true).IsSuccess);
        Assert.Equal("StockMove.InvalidDate", item.Post(StockMoveKind.In, 1m, Today.AddDays(2), Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.Equal("StockMove.InvalidDate", item.Post(StockMoveKind.In, 1m, default, Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.Equal("StockMove.InvalidText", item.Post(StockMoveKind.In, 1m, Today, Today, new string('r', 41), null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
        Assert.Equal("StockMove.InvalidText", item.Post(StockMoveKind.In, 1m, Today, Today, null, new string('n', 201), StockMoveSource.Manual, null, Now, null, true).Error.Code);
    }

    [Fact]
    public void An_in_then_an_out_keep_the_signed_delta_and_the_balance_after_each()
    {
        var item = Item(70m);

        var added = Post(item, StockMoveKind.In, 50m);
        var taken = Post(item, StockMoveKind.Out, 30m);

        Assert.Equal((50m, 120m), (added.Move.Delta, added.Move.BalanceAfter));
        Assert.Equal((-30m, 90m), (taken.Move.Delta, taken.Move.BalanceAfter));
        Assert.Equal(30m, taken.Move.Qty);
        Assert.Equal(90m, item.Qty);
        Assert.False(added.Clamped || taken.Clamped);
    }

    [Fact]
    public void R3_an_adjust_stores_the_new_level_as_qty_and_the_difference_as_the_delta()
    {
        var item = Item(120m);

        var down = Post(item, StockMoveKind.Adjust, 80m);
        var same = Post(item, StockMoveKind.Adjust, 80m);
        var up = Post(item, StockMoveKind.Adjust, 100m);

        Assert.Equal((80m, -40m, 80m), (down.Move.Qty, down.Move.Delta, down.Move.BalanceAfter));
        Assert.Equal((80m, 0m, 80m), (same.Move.Qty, same.Move.Delta, same.Move.BalanceAfter));
        Assert.Equal((100m, 20m, 100m), (up.Move.Qty, up.Move.Delta, up.Move.BalanceAfter));
    }

    [Fact]
    public void R4_a_manual_out_above_the_balance_is_cut_at_zero_and_keeps_the_requested_qty()
    {
        var item = Item(120m);

        var posting = Post(item, StockMoveKind.Out, 500m);

        Assert.True(posting.Clamped);
        Assert.Equal((500m, -120m, 0m), (posting.Move.Qty, posting.Move.Delta, posting.Move.BalanceAfter));
        Assert.Equal(0m, item.Qty);
    }

    [Fact]
    public void A_strict_out_above_the_balance_is_refused_and_changes_nothing()
    {
        var item = Item(10m);

        var refused = item.Post(StockMoveKind.Out, 11m, Today, Today, null, null, StockMoveSource.VoucherIssue, null, Now, null, clamp: false);

        Assert.Equal("StockItem.Insufficient", refused.Error.Code);
        Assert.Equal(10m, item.Qty);
    }

    [Fact]
    public void The_balance_may_not_pass_the_column_limit()
    {
        var item = Item(StockItem.MaxQty);

        Assert.Equal("StockMove.BalanceTooLarge", item.Post(StockMoveKind.In, 1m, Today, Today, null, null, StockMoveSource.Manual, null, Now, null, true).Error.Code);
    }

    [Fact]
    public void The_balance_always_equals_the_sum_of_the_deltas()
    {
        var item = StockItem.Create(Draft()).Value;
        var deltas = new List<decimal>();
        var rng = new Random(11);
        for (var i = 0; i < 200; i++)
        {
            var kind = (StockMoveKind)rng.Next(0, 3);
            var qty = kind == StockMoveKind.Adjust ? rng.Next(0, 300) : rng.Next(1, 120);
            deltas.Add(Post(item, kind, qty).Move.Delta);
            Assert.Equal(deltas.Sum(), item.Qty);
            Assert.True(item.Qty >= 0);
        }
    }

    [Theory]
    [InlineData(0, 10, "out")]
    [InlineData(10, 10, "low")]
    [InlineData(1, 10, "low")]
    [InlineData(11, 10, "ok")]
    public void The_level_follows_the_front_end(int qty, int min, string level) => Assert.Equal(level, StockRules.Level(qty, min));

    [Theory]
    [InlineData(95, 120, 145)]
    [InlineData(0, 150, 300)]
    [InlineData(500, 100, 0)]
    public void R18_the_reorder_quantity_tops_up_to_twice_the_minimum(int qty, int min, int expected) => Assert.Equal(expected, StockRules.ReorderQty(qty, min));
}
