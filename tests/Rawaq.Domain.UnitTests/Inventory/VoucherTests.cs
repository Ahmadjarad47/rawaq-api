using Rawaq.Domain.Inventory;

namespace Rawaq.Domain.UnitTests.Inventory;

/// <summary>Spec 07 R9 to R13: the voucher lines are merged, only a draft is edited, issued or deleted, the shortages are every line the balance cannot cover.</summary>
public sealed class VoucherTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static StockItem Item(string name, decimal qty)
    {
        var item = StockItem.Create(new StockItemDraft(name, "profile", "متر", 0, 1m, null, null, true)).Value;
        if (qty > 0)
        {
            item.Post(StockMoveKind.Adjust, qty, Today, Today, null, null, StockMoveSource.Opening, null, Now, null, false);
        }

        return item;
    }

    private static VoucherLineDraft L(Guid item, decimal qty) => new(item, qty);

    private static VoucherDraft Draft(params VoucherLineDraft[] lines) => new(null, Today, " ملاحظة ", lines);

    private static Voucher NewVoucher(params VoucherLineDraft[] lines) => Voucher.Create("ISS-0010", Draft(lines)).Value;

    [Theory]
    [InlineData(9, "ISS-0009")]
    [InlineData(10000, "ISS-10000")]
    public void The_number_has_at_least_four_digits(long n, string expected) => Assert.Equal(expected, Voucher.FormatNo(n));

    [Fact]
    public void R9_duplicate_items_are_merged_and_the_first_position_is_kept()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var voucher = NewVoucher(L(a, 2m), L(b, 1m), L(a, 3m));

        Assert.Equal([(a, 5m, (short)1), (b, 1m, (short)2)], voucher.Lines.OrderBy(l => l.LineNo).Select(l => (l.ItemId, l.Qty, l.LineNo)));
        Assert.Equal("ملاحظة", voucher.Note);
        Assert.Equal(VoucherStatus.Draft, voucher.Status);
    }

    [Fact]
    public void R9_a_voucher_needs_a_line_with_an_item_and_a_quantity_above_zero()
    {
        Assert.Equal("Voucher.NoLines", Voucher.Create("ISS-1", Draft()).Error.Code);
        Assert.Equal("Voucher.LineInvalid", Voucher.Create("ISS-1", Draft(L(Guid.Empty, 1m))).Error.Code);
        Assert.Equal("Voucher.LineInvalid", Voucher.Create("ISS-1", Draft(L(Guid.NewGuid(), 0m))).Error.Code);
        Assert.Equal("Voucher.LineInvalid", Voucher.Create("ISS-1", Draft(L(Guid.NewGuid(), 1.0001m))).Error.Code);
        Assert.Equal("Voucher.TooManyLines", Voucher.Create("ISS-1", Draft([.. Enumerable.Range(0, 101).Select(_ => new VoucherLineDraft(Guid.NewGuid(), 1m))])).Error.Code);
        Assert.Equal("Voucher.NoteInvalid", Voucher.Create("ISS-1", new VoucherDraft(null, Today, new string('n', 201), [L(Guid.NewGuid(), 1m)])).Error.Code);
        Assert.Equal("Voucher.DateInvalid", Voucher.Create("ISS-1", new VoucherDraft(null, default, null, [L(Guid.NewGuid(), 1m)])).Error.Code);
    }

    [Fact]
    public void R11_a_draft_is_edited_in_place_keeping_the_lines_of_items_that_stay()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var voucher = NewVoucher(L(a, 1m), L(b, 2m));

        var result = voucher.ApplyDraft(new VoucherDraft(Guid.NewGuid(), Today.AddDays(1), null, [L(c, 4m), L(b, 9m)]), Now, null);

        Assert.True(result.IsSuccess);
        Assert.Equal([(c, 4m, (short)1), (b, 9m, (short)2)], voucher.Lines.OrderBy(l => l.LineNo).Select(l => (l.ItemId, l.Qty, l.LineNo)));
        Assert.Equal(Today.AddDays(1), voucher.VoucherDate);
        Assert.NotNull(voucher.UpdatedAt);
    }

    [Fact]
    public void R12_the_shortages_list_every_line_above_the_balance_with_need_have_and_missing()
    {
        var enough = Item("A", 100m);
        var short1 = Item("B", 5m);
        var empty = Item("C", 0m);
        var voucher = NewVoucher(L(enough.Id, 100m), new(short1.Id, 8m), L(empty.Id, 3m));
        var items = new[] { enough, short1, empty }.ToDictionary(i => i.Id);

        var shortages = voucher.Shortages(items);

        Assert.Equal([("B", 8m, 5m, 3m), ("C", 3m, 0m, 3m)], shortages.Select(s => (s.ItemName, s.Need, s.Have, s.Missing)));
        Assert.Empty(NewVoucher(L(enough.Id, 100m)).Shortages(items));
    }

    [Fact]
    public void R12_only_a_draft_is_issued_and_it_keeps_who_and_when()
    {
        var voucher = NewVoucher(L(Guid.NewGuid(), 1m));

        Assert.True(voucher.Issue(" مستودع ", Now).IsSuccess);
        Assert.Equal((VoucherStatus.Issued, "مستودع", (DateTimeOffset?)Now), (voucher.Status, voucher.IssuedBy, voucher.IssuedAt));
        Assert.Equal("Voucher.NotDraft", voucher.Issue(null, Now).Error.Code);
        Assert.Equal("Voucher.NotDraft", voucher.ApplyDraft(Draft(L(Guid.NewGuid(), 1m)), Now, null).Error.Code);
        Assert.Equal("Voucher.NotDraft", voucher.CanDelete().Error.Code);
    }

    [Fact]
    public void R13_cancelling_a_draft_posts_nothing_and_an_issued_one_asks_for_the_compensating_moves()
    {
        var draft = NewVoucher(L(Guid.NewGuid(), 1m));
        var issued = NewVoucher(L(Guid.NewGuid(), 1m));
        issued.Issue(null, Now);

        Assert.True(draft.Cancel(Now, out var draftWasIssued).IsSuccess);
        Assert.True(issued.Cancel(Now, out var issuedWasIssued).IsSuccess);

        Assert.False(draftWasIssued);
        Assert.True(issuedWasIssued);
        Assert.Equal(VoucherStatus.Cancelled, issued.Status);
        Assert.NotNull(issued.IssuedAt);
        Assert.NotNull(issued.CancelledAt);
        Assert.Equal("Voucher.AlreadyCancelled", issued.Cancel(Now, out _).Error.Code);
    }

    [Fact]
    public void Only_a_draft_can_be_deleted()
    {
        Assert.True(NewVoucher(L(Guid.NewGuid(), 1m)).CanDelete().IsSuccess);
    }
}
