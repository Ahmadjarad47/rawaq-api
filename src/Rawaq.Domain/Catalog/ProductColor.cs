namespace Rawaq.Domain.Catalog;

/// <summary>One colour a product comes in (<c>catalog.product_colors</c>). A child row: change it through <see cref="Product.SetColors"/>.</summary>
public sealed class ProductColor
{
    internal ProductColor(Guid productId, string color, int sortOrder)
    {
        ProductId = productId;
        Color = color;
        SortOrder = sortOrder;
    }

    private ProductColor()
    {
    }

    public Guid ProductId { get; private set; }

    /// <summary>A <c>door-color</c> lookup code.</summary>
    public string Color { get; private set; } = string.Empty;

    public int SortOrder { get; internal set; }
}
