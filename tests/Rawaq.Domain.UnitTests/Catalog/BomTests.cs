using Rawaq.Domain.Catalog;

namespace Rawaq.Domain.UnitTests.Catalog;

/// <summary>R11, R12, R14: bill of materials rules and line numbering.</summary>
public sealed class BomTests
{
    private static readonly Guid A = Guid.CreateVersion7();
    private static readonly Guid B = Guid.CreateVersion7();
    private static readonly ProcessMinutes Minutes = new(18, 30, 10, 6);

    private static BomDraft Draft(params BomLineDraft[] lines) => new(lines, Minutes);

    private static BomLineDraft L(Guid item, decimal qty, decimal waste) => new(item, qty, waste);

    [Fact]
    public void R11_a_line_needs_an_item_a_positive_quantity_and_waste_from_0_to_100()
    {
        Assert.Equal(BomErrors.LineItemRequired, Bom.Validate(Draft(L(Guid.Empty, 1m, 0m))).Error);
        Assert.Equal(BomErrors.QtyInvalid, Bom.Validate(Draft(L(A, 0m, 0m))).Error);
        Assert.Equal(BomErrors.QtyInvalid, Bom.Validate(Draft(L(A, -1m, 0m))).Error);
        Assert.Equal(BomErrors.QtyInvalid, Bom.Validate(Draft(L(A, 1.00001m, 0m))).Error);
        Assert.Equal(BomErrors.WasteInvalid, Bom.Validate(Draft(L(A, 1m, 120m))).Error);
        Assert.Equal(BomErrors.WasteInvalid, Bom.Validate(Draft(L(A, 1m, -1m))).Error);
        Assert.True(Bom.Validate(Draft(L(A, 0.0001m, 0m), L(B, 9.4m, 100m))).IsSuccess);
    }

    [Fact]
    public void R11_the_same_item_twice_is_refused_and_so_are_more_than_100_lines()
    {
        Assert.Equal(BomErrors.DuplicateItem, Bom.Validate(Draft(L(A, 1m, 0m), L(A, 2m, 0m))).Error);

        var many = Enumerable.Range(0, 101).Select(_ => new BomLineDraft(Guid.CreateVersion7(), 1m, 0m)).ToArray();
        Assert.Equal(BomErrors.TooManyLines, Bom.Validate(Draft(many)).Error);
        Assert.True(Bom.Validate(Draft(many[..100])).IsSuccess);
    }

    [Fact]
    public void R11_a_bom_without_lines_is_allowed()
    {
        Assert.True(Bom.Validate(Draft()).IsSuccess);
        Assert.Empty(Bom.Create(Guid.NewGuid(), Draft()).Value.Lines);
    }

    [Theory]
    [InlineData(-1, 0, 0, 0)]
    [InlineData(0, 10000, 0, 0)]
    [InlineData(0, 0, 1.005, 0)]
    [InlineData(0, 0, 0, -0.01)]
    public void R12_each_stage_has_zero_to_9999_minutes_with_two_decimals(double cutting, double assembly, double finishing, double packing) =>
        Assert.Equal(
            BomErrors.MinutesInvalid,
            Bom.Validate(new BomDraft([], new ProcessMinutes((decimal)cutting, (decimal)assembly, (decimal)finishing, (decimal)packing))).Error);

    [Fact]
    public void R12_the_limits_are_allowed() =>
        Assert.True(Bom.Validate(new BomDraft([], new ProcessMinutes(0m, 9999m, 0.01m, 5.25m))).IsSuccess);

    [Fact]
    public void Line_numbers_follow_the_order_of_the_lines_from_one_and_the_total_is_the_sum_of_the_stages()
    {
        var bom = Bom.Create(Guid.NewGuid(), Draft(L(A, 9.4m, 5m), L(B, 3m, 0m))).Value;

        Assert.Equal([1, 2], bom.Lines.Select(l => l.LineNo));
        Assert.Equal([A, B], bom.Lines.Select(l => l.StockItemId));
        Assert.Equal(64m, bom.ProcessMinutes.Total);
        Assert.Equal(18m, bom.CuttingMin);
        Assert.Equal(6m, bom.PackingMin);
    }

    [Fact]
    public void The_quantity_with_waste_is_quantity_times_one_plus_waste_to_four_decimals()
    {
        var bom = Bom.Create(Guid.NewGuid(), Draft(L(A, 9.4m, 5m), L(B, 3m, 0m))).Value;

        Assert.Equal(9.87m, bom.Lines.First().QtyWithWaste);
        Assert.Equal(3m, bom.Lines.Last().QtyWithWaste);
    }

    [Fact]
    public void Update_replaces_the_minutes_and_touches_the_bom()
    {
        var bom = Bom.Create(Guid.NewGuid(), Draft(L(A, 1m, 0m))).Value;
        var at = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

        var result = bom.Update(new BomDraft([], new ProcessMinutes(1, 2, 3, 4)), at, null);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, bom.ProcessMinutes.Total);
        Assert.Equal(at, bom.UpdatedAt);
    }

    [Fact]
    public void An_invalid_update_changes_nothing()
    {
        var bom = Bom.Create(Guid.NewGuid(), Draft(L(A, 1m, 0m))).Value;

        var result = bom.Update(Draft(L(A, 0m, 0m)), DateTimeOffset.UtcNow, null);

        Assert.Equal(BomErrors.QtyInvalid, result.Error);
        Assert.Single(bom.Lines);
        Assert.Null(bom.UpdatedAt);
    }

    [Fact]
    public void The_unknown_stock_item_error_lists_the_missing_ids()
    {
        var error = BomErrors.UnknownStockItem([A, B]);

        Assert.Equal("Bom.UnknownStockItem", error.Code);
        Assert.Equal([A, B], (IReadOnlyList<Guid>)error.Extensions!["itemIds"]!);
    }
}
