namespace Rawaq.Domain.Sales;

/// <summary>A payment on an order (<c>sales.order_payments</c>). It is never edited: a wrong one is deleted and added again (R13).</summary>
public sealed class OrderPayment
{
    public const int NoteMaxLength = 300;

    internal OrderPayment(Guid orderId, string receiptNo, decimal amount, DateOnly paidOn, PaymentMethod method, string? note, DateTimeOffset createdAt, Guid? createdBy)
    {
        Id = Guid.CreateVersion7();
        OrderId = orderId;
        ReceiptNo = receiptNo;
        Amount = amount;
        PaidOn = paidOn;
        Method = method;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CreatedAt = createdAt;
        CreatedBy = createdBy;
    }

    private OrderPayment()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    /// <summary>The receipt number <c>RCT-YYYY-NNNNN</c> (part 13 R6), taken in the transaction that adds the payment. A deleted payment leaves a gap.</summary>
    public string ReceiptNo { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public DateOnly PaidOn { get; private set; }

    public PaymentMethod Method { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    /// <summary>Part 13: <c>RCT-{year}-{n:D5}</c>.</summary>
    public static string FormatReceiptNo(int year, long number) =>
        "RCT-" + year.ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + "-" + number.ToString("00000", System.Globalization.CultureInfo.InvariantCulture);
}
