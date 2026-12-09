using Rawaq.Domain.Sales;

namespace Rawaq.Domain.UnitTests.Sales;

/// <summary>Spec 13 R1 to R3 and R6: issuing the invoice once, the refusals and the receipt number of a payment.</summary>
public sealed class OrderInvoiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static Order NewOrder(decimal price = 50m, int qty = 2) =>
        Order.Create("ORD-2026-00001", new OrderDraft(Guid.NewGuid(), "فيلا", Today.AddDays(14), null, [new(null, Guid.NewGuid(), qty, price, "white", 90, 210)]), Today, Now).Value;

    [Theory]
    [InlineData(2026, 1, "INV-2026-00001")]
    [InlineData(2027, 12, "INV-2027-00012")]
    [InlineData(2026, 123456, "INV-2026-123456")]
    public void The_invoice_number_has_the_year_and_at_least_five_digits(int year, long n, string expected) => Assert.Equal(expected, Order.FormatInvoiceNo(year, n));

    [Theory]
    [InlineData(2026, 31, "RCT-2026-00031")]
    [InlineData(2027, 1, "RCT-2027-00001")]
    public void R6_the_receipt_number_has_the_year_and_at_least_five_digits(int year, long n, string expected) => Assert.Equal(expected, OrderPayment.FormatReceiptNo(year, n));

    [Fact]
    public void R1_a_new_order_has_no_invoice_and_issuing_fixes_the_number_and_the_instant()
    {
        var order = NewOrder();
        Assert.Null(order.InvoiceNo);
        Assert.Null(order.InvoicedAt);

        var result = order.IssueInvoice("INV-2026-00001", Now, null, out var issued);

        Assert.True(result.IsSuccess);
        Assert.True(issued);
        Assert.Equal("INV-2026-00001", order.InvoiceNo);
        Assert.Equal(Now, order.InvoicedAt);
    }

    [Fact]
    public void R1_issuing_again_changes_nothing_and_says_it_did_not_issue()
    {
        var order = NewOrder();
        order.IssueInvoice("INV-2026-00001", Now, null, out _);

        var again = order.IssueInvoice("INV-2026-00099", Now.AddDays(1), null, out var issued);

        Assert.True(again.IsSuccess);
        Assert.False(issued);
        Assert.Equal("INV-2026-00001", order.InvoiceNo);
        Assert.Equal(Now, order.InvoicedAt);
    }

    [Fact]
    public void R2_a_cancelled_order_gets_no_new_invoice_but_one_already_issued_stays()
    {
        var cancelled = NewOrder();
        cancelled.Cancel(Now);
        var issuedBefore = NewOrder();
        issuedBefore.IssueInvoice("INV-2026-00002", Now, null, out _);
        issuedBefore.Cancel(Now);

        var refused = cancelled.IssueInvoice("INV-2026-00003", Now, null, out var issued);
        var kept = issuedBefore.IssueInvoice("INV-2026-00004", Now, null, out _);

        Assert.Equal("Order.Cancelled", refused.Error.Code);
        Assert.False(issued);
        Assert.Null(cancelled.InvoiceNo);
        Assert.True(kept.IsSuccess);
        Assert.Equal("INV-2026-00002", issuedBefore.InvoiceNo);
    }

    [Fact]
    public void R3_an_order_with_a_zero_total_is_refused()
    {
        var free = NewOrder(price: 0m);

        var result = free.IssueInvoice("INV-2026-00001", Now, null, out _);

        Assert.Equal("Invoice.Empty", result.Error.Code);
        Assert.Equal(Rawaq.Domain.Common.ErrorType.Conflict, result.Error.Type);
        Assert.Null(free.InvoiceNo);
    }

    [Fact]
    public void R6_a_payment_keeps_the_receipt_number_it_was_given()
    {
        var order = NewOrder();

        var payment = order.AddPayment("RCT-2026-00031", 30m, Today, PaymentMethod.Cash, null, Today, Now, null).Value;

        Assert.Equal("RCT-2026-00031", payment.ReceiptNo);
    }
}
