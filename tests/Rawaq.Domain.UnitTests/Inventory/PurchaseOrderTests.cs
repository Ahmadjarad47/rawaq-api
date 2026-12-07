using Rawaq.Domain.Inventory;

namespace Rawaq.Domain.UnitTests.Inventory;

/// <summary>Spec 07 R14 to R17: the purchase order transitions, the send checks, who may edit and delete, and the stored total.</summary>
public sealed class PurchaseOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static PoLineDraft P(Guid item, decimal qty, decimal cost) => new(item, qty, cost);

    private static PurchaseOrderDraft Draft(string? supplier = " الخليج ", params PoLineDraft[] lines) =>
        new(supplier, Today, Today.AddDays(7), " ملاحظة ", lines);

    private static PurchaseOrder New(string? supplier = "الخليج", params PoLineDraft[] lines) =>
        PurchaseOrder.Create("PO-0004", Draft(supplier, lines.Length == 0 ? [P(Guid.NewGuid(), 10m, 1.5m)] : lines)).Value;

    [Theory]
    [InlineData(3, "PO-0003")]
    [InlineData(12345, "PO-12345")]
    public void The_number_has_at_least_four_digits(long n, string expected) => Assert.Equal(expected, PurchaseOrder.FormatNo(n));

    [Fact]
    public void A_new_order_is_a_draft_with_the_total_of_its_lines()
    {
        var order = New("الخليج", P(Guid.NewGuid(), 300m, 2.9m), P(Guid.NewGuid(), 145m, 3.1m));

        Assert.Equal(PurchaseOrderStatus.Draft, order.Status);
        Assert.Equal(1319.5m, order.Total);
        Assert.Equal("الخليج", order.Supplier);
        Assert.Equal("ملاحظة", order.Notes);
    }

    [Fact]
    public void The_total_rounds_each_line_to_three_decimals()
    {
        var order = New("x", P(Guid.NewGuid(), 0.001m, 0.5m), P(Guid.NewGuid(), 1.5m, 0.333m));

        Assert.Equal(0.001m + 0.500m, order.Total);
    }

    [Fact]
    public void A_draft_may_have_an_empty_supplier_and_no_lines_but_the_limits_apply()
    {
        Assert.True(PurchaseOrder.Create("PO-1", Draft("", [])).IsSuccess);
        Assert.Equal("PurchaseOrder.SupplierInvalid", PurchaseOrder.Create("PO-1", Draft(new string('s', 121))).Error.Code);
        Assert.Equal("PurchaseOrder.DateInvalid", PurchaseOrder.Create("PO-1", new PurchaseOrderDraft("x", Today, Today.AddDays(-1), null, [])).Error.Code);
        Assert.Equal("PurchaseOrder.NotesInvalid", PurchaseOrder.Create("PO-1", new PurchaseOrderDraft("x", Today, Today, new string('n', 501), [])).Error.Code);
        Assert.Equal("PurchaseOrder.LineInvalid", PurchaseOrder.Create("PO-1", Draft("x", new PoLineDraft(Guid.NewGuid(), 0m, 1m))).Error.Code);
        Assert.Equal("PurchaseOrder.LineInvalid", PurchaseOrder.Create("PO-1", Draft("x", new PoLineDraft(Guid.NewGuid(), 1m, -1m))).Error.Code);
        Assert.Equal("PurchaseOrder.LineInvalid", PurchaseOrder.Create("PO-1", Draft("x", new PoLineDraft(Guid.NewGuid(), 1m, 1.0001m))).Error.Code);
        var item = Guid.NewGuid();
        Assert.Equal("PurchaseOrder.DuplicateItem", PurchaseOrder.Create("PO-1", Draft("x", new PoLineDraft(item, 1m, 1m), new PoLineDraft(item, 2m, 1m))).Error.Code);
        Assert.Equal("PurchaseOrder.TooManyLines", PurchaseOrder.Create("PO-1", Draft("x", [.. Enumerable.Range(0, 101).Select(_ => new PoLineDraft(Guid.NewGuid(), 1m, 1m))])).Error.Code);
        Assert.Equal("PurchaseOrder.TotalTooLarge", PurchaseOrder.Create("PO-1", Draft("x", [.. Enumerable.Range(0, 11).Select(_ => new PoLineDraft(Guid.NewGuid(), 9_999_999m, 999_999m))])).Error.Code);
    }

    [Fact]
    public void R14_the_only_transitions_are_draft_to_sent_draft_to_cancelled_sent_to_received_and_sent_to_cancelled()
    {
        var received = New();
        received.Send(Now);
        Assert.True(received.Receive(Now).IsSuccess);

        var draftReceive = New();
        var cancelled = New();
        cancelled.Cancel(Now);
        var sent = New();
        sent.Send(Now);

        Assert.Equal("PurchaseOrder.InvalidTransition", draftReceive.Receive(Now).Error.Code);
        Assert.Equal("PurchaseOrder.InvalidTransition", received.Cancel(Now).Error.Code);
        Assert.Equal("PurchaseOrder.InvalidTransition", received.Send(Now).Error.Code);
        Assert.Equal("PurchaseOrder.InvalidTransition", cancelled.Send(Now).Error.Code);
        Assert.Equal("PurchaseOrder.InvalidTransition", cancelled.Receive(Now).Error.Code);
        Assert.Equal("PurchaseOrder.InvalidTransition", sent.Send(Now).Error.Code);
        Assert.True(sent.Cancel(Now).IsSuccess);
        Assert.Equal((PurchaseOrderStatus.Cancelled, (DateTimeOffset?)Now), (sent.Status, sent.CancelledAt));
    }

    [Fact]
    public void R15_sending_needs_a_supplier_and_a_line()
    {
        var noSupplier = New("   ");
        var noLines = PurchaseOrder.Create("PO-2", Draft("x", [])).Value;
        var ok = New();

        Assert.Equal("PurchaseOrder.SupplierRequired", noSupplier.Send(Now).Error.Code);
        Assert.Equal("PurchaseOrder.NoLines", noLines.Send(Now).Error.Code);
        Assert.True(ok.Send(Now).IsSuccess);
        Assert.Equal((PurchaseOrderStatus.Sent, (DateTimeOffset?)Now), (ok.Status, ok.SentAt));
    }

    [Fact]
    public void R16_only_a_draft_is_edited_and_only_a_draft_or_a_cancelled_order_is_deleted()
    {
        var order = New();
        var a = order.Lines.Single().ItemId;
        var b = Guid.NewGuid();

        Assert.True(order.ApplyDraft(Draft("المورد 2", new PoLineDraft(b, 2m, 3m), new PoLineDraft(a, 4m, 5m)), Now, null).IsSuccess);
        Assert.Equal([(b, (short)1), (a, (short)2)], order.Lines.OrderBy(l => l.LineNo).Select(l => (l.ItemId, l.LineNo)));
        Assert.Equal(26m, order.Total);
        Assert.True(order.CanDelete().IsSuccess);

        order.Send(Now);
        Assert.Equal("PurchaseOrder.NotEditable", order.ApplyDraft(Draft(), Now, null).Error.Code);
        Assert.Equal("PurchaseOrder.NotDeletable", order.CanDelete().Error.Code);
        order.Cancel(Now);
        Assert.True(order.CanDelete().IsSuccess);

        var received = New();
        received.Send(Now);
        received.Receive(Now);
        Assert.Equal("PurchaseOrder.NotDeletable", received.CanDelete().Error.Code);
    }

    [Fact]
    public void Open_means_draft_or_sent()
    {
        Assert.True(PurchaseOrder.IsOpen(PurchaseOrderStatus.Draft));
        Assert.True(PurchaseOrder.IsOpen(PurchaseOrderStatus.Sent));
        Assert.False(PurchaseOrder.IsOpen(PurchaseOrderStatus.Received));
        Assert.False(PurchaseOrder.IsOpen(PurchaseOrderStatus.Cancelled));
    }
}
