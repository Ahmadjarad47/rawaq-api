using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog;

/// <summary>
/// A door model (<c>catalog.products</c>) with its colours. Type and family are lookup codes; the size limits are the ones the 3D engine
/// draws (<c>DOOR_LIMITS</c>), not the quote limits of the settings. The colours are child rows: changing them touches the product so its
/// ETag, audit and events move with them.
/// </summary>
public sealed class Product : AuditableEntity
{
    public const int NameMaxLength = 120;
    public const int DescriptionMaxLength = 1000;
    public const int MinWidth = 60;
    public const int MaxWidth = 150;
    public const int MinHeight = 180;
    public const int MaxHeight = 260;
    public const decimal MaxPrice = 99999.999m;

    private readonly List<ProductColor> _colors = [];

    private Product()
    {
    }

    public string Slug { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    public string Family { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public int Width { get; private set; }

    public int Height { get; private set; }

    public decimal Price { get; private set; }

    public bool Active { get; private set; }

    public string? Description { get; private set; }

    public IReadOnlyCollection<ProductColor> Colors => _colors;

    /// <summary>The colour codes in display order.</summary>
    public IReadOnlyList<string> ColorCodes => [.. _colors.OrderBy(c => c.SortOrder).Select(c => c.Color)];

    /// <summary>R1, R2, R3 (shape) and the slug and description shape. The slug may be missing (the handler makes one, R5).</summary>
    public static Result Validate(ProductDraft d)
    {
        if (!NameFits(d.Name) || !NameFits(d.NameEn))
        {
            return ProductErrors.NameRequired;
        }

        if (d.Width is < MinWidth or > MaxWidth || d.Height is < MinHeight or > MaxHeight)
        {
            return ProductErrors.SizeInvalid;
        }

        if (d.Price <= 0 || d.Price > MaxPrice || decimal.Round(d.Price, 3) != d.Price)
        {
            return ProductErrors.PriceInvalid;
        }

        var colors = d.Colors ?? [];
        if (colors.Count == 0 || colors.Any(string.IsNullOrWhiteSpace) || colors.Select(c => c.Trim()).Distinct(StringComparer.Ordinal).Count() != colors.Count)
        {
            return ProductErrors.ColorsRequired;
        }

        if (string.IsNullOrWhiteSpace(d.Type) || string.IsNullOrWhiteSpace(d.Family))
        {
            return ProductErrors.UnknownReference;
        }

        if (d.Slug is not null && !ProductSlug.IsValid(d.Slug.Trim()))
        {
            return ProductErrors.SlugInvalid;
        }

        return (d.Description?.Trim().Length ?? 0) > DescriptionMaxLength ? ProductErrors.DescriptionInvalid : Result.Success();
    }

    /// <summary>Builds the product. The slug is final (given or made by the handler).</summary>
    public static Result<Product> Create(ProductDraft draft, string slug)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        if (!ProductSlug.IsValid(slug))
        {
            return ProductErrors.SlugInvalid;
        }

        var product = new Product { Slug = slug };
        product.Assign(draft);
        product.SetColors(draft.Colors);
        return product;
    }

    /// <summary>
    /// R1 to R3 and the new slug (the handler keeps the old one when the draft has none). A change of colours alone touches the product
    /// (<paramref name="at"/>, <paramref name="by"/>) so its version moves.
    /// </summary>
    public Result Update(ProductDraft draft, string slug, DateTimeOffset at, Guid? by)
    {
        var valid = Validate(draft);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (!ProductSlug.IsValid(slug))
        {
            return ProductErrors.SlugInvalid;
        }

        Slug = slug;
        Assign(draft);
        if (SetColors(draft.Colors))
        {
            SetUpdated(at, by);
        }

        return Result.Success();
    }

    /// <summary>Marks the product as changed although only child rows moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    /// <summary>Makes the colours exactly <paramref name="codes"/> in that order. Returns true when anything changed.</summary>
    private bool SetColors(IReadOnlyList<string> codes)
    {
        var wanted = codes.Select(c => c.Trim()).ToList();
        var changed = false;

        changed |= _colors.RemoveAll(c => !wanted.Contains(c.Color, StringComparer.Ordinal)) > 0;
        for (var i = 0; i < wanted.Count; i++)
        {
            var existing = _colors.FirstOrDefault(c => c.Color == wanted[i]);
            if (existing is null)
            {
                _colors.Add(new ProductColor(Id, wanted[i], i));
                changed = true;
            }
            else if (existing.SortOrder != i)
            {
                existing.SortOrder = i;
                changed = true;
            }
        }

        return changed;
    }

    private static bool NameFits(string? text) => text?.Trim().Length is > 0 and <= NameMaxLength;

    private void Assign(ProductDraft d)
    {
        Type = d.Type.Trim();
        Family = d.Family.Trim();
        Name = d.Name.Trim();
        NameEn = d.NameEn.Trim();
        Width = d.Width;
        Height = d.Height;
        Price = d.Price;
        Active = d.Active;
        Description = string.IsNullOrWhiteSpace(d.Description) ? null : d.Description.Trim();
    }
}
