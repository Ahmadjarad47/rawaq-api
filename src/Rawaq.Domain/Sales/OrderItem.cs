namespace Rawaq.Domain.Sales;

/// <summary>
/// A line of an order (<c>sales.order_items</c>), a child of the <see cref="Order"/> with an id of its own (R6). The product is a foreign key (RESTRICT);
/// the colour is a <c>door-color</c> lookup code. Change it only through the order, which keeps the totals and touches the root.
/// </summary>
public sealed class OrderItem
{
    internal OrderItem(Guid orderId, int lineNo, OrderItemDraft d)
    {
        Id = Guid.CreateVersion7();
        OrderId = orderId;
        LineNo = (short)lineNo;
        Assign(d);
    }

    private OrderItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    /// <summary>The position in the list, from 1. A line keeps its number when the order is edited; a new line takes the next free one.</summary>
    public short LineNo { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>A <c>door-color</c> lookup code, or null.</summary>
    public string? Color { get; private set; }

    public short? Width { get; private set; }

    public short? Height { get; private set; }

    public int Qty { get; private set; }

    public decimal UnitPrice { get; private set; }

    /// <summary><c>qty x unit_price</c> (a generated column in the database).</summary>
    public decimal LineTotal => Qty * UnitPrice;

    internal void Assign(OrderItemDraft d)
    {
        ProductId = d.ProductId;
        Color = string.IsNullOrWhiteSpace(d.Color) ? null : d.Color.Trim();
        Width = (short?)d.Width;
        Height = (short?)d.Height;
        Qty = d.Qty;
        UnitPrice = d.UnitPrice;
    }
}
