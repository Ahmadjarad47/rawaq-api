namespace Rawaq.Domain.Sales;

/// <summary>A payment on an order (<c>sales.order_payments</c>). It is never edited: a wrong one is deleted and added again (R13).</summary>
public sealed class OrderPayment
{
    public const int NoteMaxLength = 300;

    internal OrderPayment(Guid orderId, decimal amount, DateOnly paidOn, PaymentMethod method, string? note, DateTimeOffset createdAt, Guid? createdBy)
    {
        Id = Guid.CreateVersion7();
        OrderId = orderId;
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

    public decimal Amount { get; private set; }

    public DateOnly PaidOn { get; private set; }

    public PaymentMethod Method { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
