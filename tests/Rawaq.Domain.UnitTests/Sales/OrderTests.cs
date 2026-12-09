using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Sales;

/// <summary>Spec 06: the aggregate rules R1 to R16 (the stage machine, cancel and re-open, payments, the draft and the derived values).</summary>
public sealed class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 7);
    private const string Receipt = "RCT-2026-00001";

    private static OrderItemDraft Item(int qty = 2, decimal price = 50m, Guid? id = null, string? color = "white") =>
        new(id, Guid.NewGuid(), qty, price, color, 90, 210);

    private static OrderDraft Draft(params OrderItemDraft[] items) =>
        new(Guid.NewGuid(), " فيلا القرين ", Today.AddDays(14), " ملاحظة ", items.Length == 0 ? [Item()] : items);

    private static Order NewOrder(params OrderItemDraft[] items) => Order.Create("ORD-2026-00001", Draft(items), Today, Now).Value;

    private static Order WithStage(int stage)
    {
        var order = NewOrder();
        order.MoveToStage(stage, Now, out _);
        return order;
    }

    [Theory]
    [InlineData(2026, 1, "ORD-2026-00001")]
    [InlineData(2027, 29, "ORD-2027-00029")]
    [InlineData(2026, 100000, "ORD-2026-100000")]
    public void R1_the_number_has_the_year_and_at_least_five_digits(int year, long n, string expected) => Assert.Equal(expected, Order.FormatNo(year, n));

    [Fact]
    public void A_new_order_is_pending_at_stage_zero_with_the_totals_of_its_lines()
    {
        var order = NewOrder(Item(2, 50m), Item(3, 10.5m));

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(0, order.Stage);
        Assert.Equal(131.5m, order.Total);
        Assert.Equal(0m, order.Paid);
        Assert.Equal(131.5m, order.Due);
        Assert.Equal(5, order.DoorCount);
        Assert.Equal("فيلا القرين", order.Site);
        Assert.Equal("ملاحظة", order.Notes);
        Assert.Equal(Today, order.OrderDate);
        Assert.Equal(Now, order.StageChangedAt);
        Assert.Equal([(short)1, (short)2], order.Items.Select(i => i.LineNo));
        Assert.Null(order.CompletedAt);
    }

    [Fact]
    public void R2_the_draft_needs_a_customer_a_site_lines_and_whole_quantities()
    {
        var good = Draft();

        Assert.Equal("Order.CustomerRequired", Order.Validate(good with { CustomerId = Guid.Empty }).Error.Code);
        Assert.Equal("Order.SiteInvalid", Order.Validate(good with { Site = "  " }).Error.Code);
        Assert.Equal("Order.SiteInvalid", Order.Validate(good with { Site = new string('x', 151) }).Error.Code);
        Assert.Equal("Order.ItemsInvalid", Order.Validate(good with { Items = [] }).Error.Code);
        Assert.Equal("Order.ItemsInvalid", Order.Validate(good with { Items = [.. Enumerable.Range(0, 101).Select(_ => Item())] }).Error.Code);
        Assert.Equal("Order.QtyInvalid", Order.Validate(good with { Items = [Item(0)] }).Error.Code);
        Assert.Equal("Order.QtyInvalid", Order.Validate(good with { Items = [Item(10_001)] }).Error.Code);
        Assert.Equal("Order.PriceInvalid", Order.Validate(good with { Items = [Item(1, -1m)] }).Error.Code);
        Assert.Equal("Order.PriceInvalid", Order.Validate(good with { Items = [Item(1, 1.0001m)] }).Error.Code);
        Assert.Equal("Order.SizeInvalid", Order.Validate(good with { Items = [Item() with { Width = 0 }] }).Error.Code);
        Assert.Equal("Order.NotesInvalid", Order.Validate(good with { Notes = new string('n', 2001) }).Error.Code);
        Assert.Equal("Order.TotalTooLarge", Order.Validate(good with { Items = [.. Enumerable.Range(0, 100).Select(_ => Item(10_000, 99_999.999m))] }).Error.Code);
        Assert.True(Order.Validate(good).IsSuccess);
    }

    [Fact]
    public void R5_the_due_date_may_not_be_before_the_order_date()
    {
        var create = Order.Create("ORD-2026-00001", Draft() with { DueDate = Today.AddDays(-1) }, Today, Now);
        var sameDay = Order.Create("ORD-2026-00001", Draft() with { DueDate = Today }, Today, Now);

        Assert.Equal("Order.DueBeforeOrderDate", create.Error.Code);
        Assert.True(sameDay.IsSuccess);
    }

    [Theory]
    [InlineData(OrderStatus.Pending, 0, 2, OrderStatus.InProgress, 2)]
    [InlineData(OrderStatus.InProgress, 4, 5, OrderStatus.Completed, 5)]
    [InlineData(OrderStatus.Completed, 5, 0, OrderStatus.Pending, 0)]
    [InlineData(OrderStatus.Completed, 5, 3, OrderStatus.InProgress, 3)]
    [InlineData(OrderStatus.InProgress, 3, 0, OrderStatus.InProgress, 0)]
    public void S6_5_the_stage_machine_follows_with_stage_of_the_front_end(OrderStatus fromStatus, int fromStage, int to, OrderStatus status, int stage)
    {
        var order = WithStage(fromStage);
        Assert.Equal(fromStatus, order.Status);

        var result = order.MoveToStage(to, Now.AddHours(1), out var changed);

        Assert.True(result.IsSuccess);
        Assert.True(changed);
        Assert.Equal(status, order.Status);
        Assert.Equal(stage, order.Stage);
        Assert.Equal(Now.AddHours(1), order.StageChangedAt);
        Assert.Equal(status == OrderStatus.Completed ? Now.AddHours(1) : null, order.CompletedAt);
    }

    [Fact]
    public void R9_the_same_stage_changes_nothing_a_wrong_stage_is_400_and_a_cancelled_order_does_not_move()
    {
        var order = WithStage(2);
        var stamp = order.StageChangedAt;

        var same = order.MoveToStage(2, Now.AddDays(1), out var changed);
        var wrong = order.MoveToStage(6, Now, out _);
        order.Cancel(Now);
        var cancelled = order.MoveToStage(3, Now, out _);
        var cancelledSame = order.MoveToStage(2, Now, out _);

        Assert.True(same.IsSuccess);
        Assert.False(changed);
        Assert.Equal(stamp, order.StageChangedAt);
        Assert.Equal("Order.StageInvalid", wrong.Error.Code);
        Assert.Equal("Order.Cancelled", cancelled.Error.Code);
        Assert.Equal("Order.Cancelled", cancelledSame.Error.Code);
        Assert.Equal(2, order.Stage);
    }

    [Fact]
    public void S6_6_cancel_keeps_the_stage_and_reopen_restores_the_status_from_it()
    {
        var order = WithStage(3);
        var at = Now.AddHours(2);

        Assert.True(order.Cancel(at).IsSuccess);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(3, order.Stage);
        Assert.Equal(at, order.CancelledAt);
        Assert.Equal("Order.AlreadyCancelled", order.Cancel(at).Error.Code);

        Assert.True(order.Reopen(at).IsSuccess);
        Assert.Equal(OrderStatus.InProgress, order.Status);
        Assert.Null(order.CancelledAt);
        Assert.Equal("Order.NotCancelled", order.Reopen(at).Error.Code);

        var completed = WithStage(5);
        completed.Cancel(Now);
        Assert.Null(completed.CompletedAt);
        completed.Reopen(at);
        Assert.Equal(OrderStatus.Completed, completed.Status);
        Assert.Equal(at, completed.CompletedAt);

        var pending = NewOrder();
        pending.Cancel(Now);
        pending.Reopen(Now);
        Assert.Equal(OrderStatus.Pending, pending.Status);
    }

    [Fact]
    public void S6_7_a_payment_is_rounded_and_cannot_exceed_the_remaining_amount()
    {
        var order = NewOrder(Item(1, 100m));

        var over = order.AddPayment(Receipt, 100.001m, Today, PaymentMethod.Cash, null, Today, Now, null);
        var zero = order.AddPayment(Receipt, 0m, Today, PaymentMethod.Cash, null, Today, Now, null);
        var future = order.AddPayment(Receipt, 10m, Today.AddDays(1), PaymentMethod.Cash, null, Today, Now, null);
        var longNote = order.AddPayment(Receipt, 10m, Today, PaymentMethod.Cash, new string('n', 301), Today, Now, null);
        var exact = order.AddPayment(Receipt, 100.0004m, Today, PaymentMethod.Knet, " دفعة ", Today, Now, null);

        Assert.Equal("Order.PaymentExceedsDue", over.Error.Code);
        Assert.Contains("100.000", over.Error.Description, StringComparison.Ordinal);
        Assert.Equal(100m, over.Error.Extensions!["max"]);
        Assert.Equal("Order.PaymentAmountInvalid", zero.Error.Code);
        Assert.Equal("Order.PaymentInFuture", future.Error.Code);
        Assert.Equal("Order.PaymentNoteInvalid", longNote.Error.Code);
        Assert.True(exact.IsSuccess);
        Assert.Equal(100.000m, exact.Value.Amount);
        Assert.Equal("دفعة", exact.Value.Note);
        Assert.Equal(100m, order.Paid);
        Assert.Equal(0m, order.Due);
        Assert.Equal(OrderRules.Paid, OrderRules.PaymentState(order.Total, order.Paid));
    }

    [Fact]
    public void R12_the_rounding_noise_never_pushes_paid_over_the_total_and_a_cancelled_order_takes_no_payment()
    {
        var order = NewOrder(Item(1, 100m));

        var noise = order.AddPayment(Receipt, 100.0005m, Today, PaymentMethod.Cash, null, Today, Now, null);
        var tiny = NewOrder().AddPayment(Receipt, 0.0004m, Today, PaymentMethod.Cash, null, Today, Now, null);
        var cancelled = NewOrder();
        cancelled.Cancel(Now);

        Assert.True(noise.IsSuccess);
        Assert.Equal(100m, order.Paid);
        Assert.Equal("Order.PaymentAmountInvalid", tiny.Error.Code);
        Assert.Equal("Order.PaymentOnCancelled", cancelled.AddPayment(Receipt, 1m, Today, PaymentMethod.Cash, null, Today, Now, null).Error.Code);
    }

    [Fact]
    public void R13_a_payment_is_deleted_by_its_id_even_on_a_cancelled_order_and_paid_comes_back()
    {
        var order = NewOrder(Item(1, 100m));
        var first = order.AddPayment(Receipt, 30m, Today, PaymentMethod.Cash, null, Today, Now, null).Value;
        order.AddPayment(Receipt, 20m, Today, PaymentMethod.Transfer, null, Today, Now, null);
        order.Cancel(Now);

        var removed = order.RemovePayment(first.Id);
        var missing = order.RemovePayment(Guid.NewGuid());

        Assert.True(removed.IsSuccess);
        Assert.Equal(20m, order.Paid);
        Assert.Equal("Order.PaymentNotFound", missing.Error.Code);
        Assert.Single(order.Payments);
    }

    [Fact]
    public void R15_an_order_with_a_payment_cannot_be_deleted()
    {
        var order = NewOrder(Item(1, 100m));
        Assert.True(order.CanDelete().IsSuccess);

        order.AddPayment(Receipt, 10m, Today, PaymentMethod.Cash, null, Today, Now, null);

        Assert.Equal("Order.HasPayments", order.CanDelete().Error.Code);
    }

    [Fact]
    public void R6_an_edit_updates_lines_with_ids_removes_the_missing_ones_adds_new_ones_and_keeps_numbers_stage_and_payments()
    {
        var order = NewOrder(Item(2, 50m), Item(1, 20m), Item(4, 5m));
        order.MoveToStage(2, Now, out _);
        order.AddPayment(Receipt, 30m, Today, PaymentMethod.Cash, null, Today, Now, null);
        var keep = order.Items.First(i => i.LineNo == 1);
        var drop = order.Items.First(i => i.LineNo == 2);
        var third = order.Items.First(i => i.LineNo == 3);
        var later = Now.AddHours(3);

        var draft = new OrderDraft(
            Guid.NewGuid(),
            "موقع جديد",
            Today.AddDays(30),
            null,
            [Item(1, 10m) with { Id = third.Id, ProductId = third.ProductId, Color = "oak" }, Item(3, 60m) with { Id = keep.Id, ProductId = keep.ProductId }, Item(9, 1m)]);
        var result = order.ApplyDraft(draft, later, Guid.NewGuid());

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(order.Items, i => i.Id == drop.Id);
        Assert.Equal([(short)1, (short)3, (short)4], order.Items.Select(i => i.LineNo).Order());
        Assert.Equal("oak", order.Items.Single(i => i.Id == third.Id).Color);
        Assert.Equal(3 * 60m + 10m + 9m, order.Total);
        Assert.Equal(13, order.DoorCount);
        Assert.Equal(30m, order.Paid);
        Assert.Equal(2, order.Stage);
        Assert.Equal(OrderStatus.InProgress, order.Status);
        Assert.Equal("ORD-2026-00001", order.No);
        Assert.Equal(Today, order.OrderDate);
        Assert.Equal("موقع جديد", order.Site);
        Assert.Null(order.Notes);
        Assert.Equal(later, order.UpdatedAt);
    }

    [Fact]
    public void R7_to_R8_an_edit_is_refused_on_a_cancelled_order_for_a_foreign_line_and_for_a_total_below_paid()
    {
        var order = NewOrder(Item(1, 100m));
        order.AddPayment(Receipt, 60m, Today, PaymentMethod.Cash, null, Today, Now, null);
        var own = order.Items.Single();

        var below = order.ApplyDraft(Draft(Item(1, 59.999m) with { Id = own.Id }), Now, null);
        var foreign = order.ApplyDraft(Draft(Item(1, 100m) with { Id = Guid.NewGuid() }), Now, null);
        var twice = order.ApplyDraft(Draft(Item(1, 100m) with { Id = own.Id }, Item(1, 100m) with { Id = own.Id }), Now, null);
        var ok = order.ApplyDraft(Draft(Item(1, 60m) with { Id = own.Id }), Now, null);
        order.Cancel(Now);
        var cancelled = order.ApplyDraft(Draft(Item(1, 100m) with { Id = own.Id }), Now, null);

        Assert.Equal("Order.TotalBelowPaid", below.Error.Code);
        Assert.Equal("Order.ItemNotFound", foreign.Error.Code);
        Assert.Equal("Order.ItemsInvalid", twice.Error.Code);
        Assert.True(ok.IsSuccess);
        Assert.Equal("Order.Cancelled", cancelled.Error.Code);
        Assert.Equal(60m, order.Total);
    }

    [Fact]
    public void R16_the_status_key_the_late_days_and_the_payment_state_follow_today()
    {
        var due = new DateOnly(2026, 12, 1);

        Assert.Equal("overdue", OrderRules.StatusKey(OrderStatus.Pending, due, Today));
        Assert.Equal("overdue", OrderRules.StatusKey(OrderStatus.InProgress, due, Today));
        Assert.Equal("in-progress", OrderRules.StatusKey(OrderStatus.InProgress, Today, Today));
        Assert.Equal("completed", OrderRules.StatusKey(OrderStatus.Completed, due, Today));
        Assert.Equal("cancelled", OrderRules.StatusKey(OrderStatus.Cancelled, due, Today));
        Assert.Equal(6, OrderRules.LateDays(OrderStatus.Pending, due, Today));
        Assert.Equal(0, OrderRules.LateDays(OrderStatus.Completed, due, Today));
        Assert.Equal(0, OrderRules.LateDays(OrderStatus.Pending, Today, Today));
        Assert.Equal("unpaid", OrderRules.PaymentState(100m, 0m));
        Assert.Equal("partial", OrderRules.PaymentState(100m, 40m));
        Assert.Equal("paid", OrderRules.PaymentState(100m, 100m));
        Assert.Equal("unpaid", OrderRules.PaymentState(0m, 0m));
    }

    [Theory]
    [InlineData(0, "measure")]
    [InlineData(2, "quality")]
    [InlineData(5, "installed")]
    [InlineData(6, "")]
    public void The_stage_keys_are_the_front_end_ones(int stage, string key) => Assert.Equal(key, OrderStages.Key(stage));
}
