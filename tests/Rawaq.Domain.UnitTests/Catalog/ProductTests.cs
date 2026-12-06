using Rawaq.Domain.Catalog;

namespace Rawaq.Domain.UnitTests.Catalog;

/// <summary>R1 to R5: product input rules, colours, slug generation.</summary>
public sealed class ProductTests
{
    private static ProductDraft Draft() => new(
        "PVC", "plain", "باب سادة", "Plain Door", 90, 210, 38m, ["white", "beige"], true, "وصف");

    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void R1_both_names_are_required_and_at_most_120_characters()
    {
        Assert.Equal(ProductErrors.NameRequired, Product.Validate(Draft() with { Name = " " }).Error);
        Assert.Equal(ProductErrors.NameRequired, Product.Validate(Draft() with { NameEn = "" }).Error);
        Assert.Equal(ProductErrors.NameRequired, Product.Validate(Draft() with { NameEn = new string('a', 121) }).Error);
        Assert.True(Product.Validate(Draft() with { NameEn = new string('a', 120) }).IsSuccess);
    }

    [Theory]
    [InlineData(59, 210)]
    [InlineData(151, 210)]
    [InlineData(90, 179)]
    [InlineData(90, 261)]
    public void R2_the_size_stays_within_the_door_limits(int width, int height) =>
        Assert.Equal(ProductErrors.SizeInvalid, Product.Validate(Draft() with { Width = width, Height = height }).Error);

    [Fact]
    public void R2_the_size_limits_themselves_are_allowed()
    {
        Assert.True(Product.Validate(Draft() with { Width = 60, Height = 180 }).IsSuccess);
        Assert.True(Product.Validate(Draft() with { Width = 150, Height = 260 }).IsSuccess);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100000)]
    [InlineData(10.0005)]
    public void R2_the_price_is_above_zero_up_to_99999_999_with_three_decimals(double price) =>
        Assert.Equal(ProductErrors.PriceInvalid, Product.Validate(Draft() with { Price = (decimal)price }).Error);

    [Fact]
    public void R2_the_largest_price_is_allowed() =>
        Assert.True(Product.Validate(Draft() with { Price = 99999.999m }).IsSuccess);

    [Fact]
    public void R3_at_least_one_colour_without_repeats_or_blanks()
    {
        Assert.Equal(ProductErrors.ColorsRequired, Product.Validate(Draft() with { Colors = [] }).Error);
        Assert.Equal(ProductErrors.ColorsRequired, Product.Validate(Draft() with { Colors = ["white", "white"] }).Error);
        Assert.Equal(ProductErrors.ColorsRequired, Product.Validate(Draft() with { Colors = ["white", " "] }).Error);
        Assert.Equal(ProductErrors.ColorsRequired, Product.Validate(Draft() with { Colors = ["white", "white "] }).Error);
    }

    [Fact]
    public void The_slug_and_description_shapes_are_checked()
    {
        Assert.Equal(ProductErrors.SlugInvalid, Product.Validate(Draft() with { Slug = "Has Space" }).Error);
        Assert.Equal(ProductErrors.SlugInvalid, Product.Validate(Draft() with { Slug = "-x" }).Error);
        Assert.Equal(ProductErrors.SlugInvalid, Product.Validate(Draft() with { Slug = "a--b" }).Error);
        Assert.Equal(ProductErrors.SlugInvalid, Product.Validate(Draft() with { Slug = new string('a', 81) }).Error);
        Assert.True(Product.Validate(Draft() with { Slug = "pvc-plain-door-2" }).IsSuccess);
        Assert.Equal(ProductErrors.DescriptionInvalid, Product.Validate(Draft() with { Description = new string('x', 1001) }).Error);
        Assert.Equal(ProductErrors.UnknownReference, Product.Validate(Draft() with { Type = " " }).Error);
    }

    [Fact]
    public void A_new_product_keeps_the_colour_order_trimmed_values_and_no_empty_description()
    {
        var product = Product.Create(Draft() with { Name = "  باب  ", Description = "  " }, "plain-door").Value;

        Assert.Equal(["white", "beige"], product.ColorCodes);
        Assert.Equal("باب", product.Name);
        Assert.Null(product.Description);
        Assert.Equal("plain-door", product.Slug);
        Assert.True(product.Active);
    }

    [Fact]
    public void Create_refuses_a_bad_slug() =>
        Assert.Equal(ProductErrors.SlugInvalid, Product.Create(Draft(), "Bad Slug").Error);

    [Fact]
    public void Changing_only_the_colours_touches_the_product_and_an_identical_update_does_not()
    {
        var product = Product.Create(Draft(), "plain-door").Value;

        Assert.True(product.Update(Draft(), "plain-door", Now, null).IsSuccess);
        Assert.Null(product.UpdatedAt);

        Assert.True(product.Update(Draft() with { Colors = ["white", "beige", "oak"] }, "plain-door", Now, null).IsSuccess);
        Assert.Equal(Now, product.UpdatedAt);
        Assert.Equal(["white", "beige", "oak"], product.ColorCodes);
    }

    [Fact]
    public void Removing_or_reordering_colours_is_a_change()
    {
        var product = Product.Create(Draft(), "plain-door").Value;

        product.Update(Draft() with { Colors = ["beige", "white"] }, "plain-door", Now, null);
        Assert.Equal(["beige", "white"], product.ColorCodes);
        Assert.Equal(Now, product.UpdatedAt);

        var later = Now.AddHours(1);
        product.Update(Draft() with { Colors = ["beige"] }, "plain-door", later, null);
        Assert.Equal(["beige"], product.ColorCodes);
        Assert.Single(product.Colors);
        Assert.Equal(later, product.UpdatedAt);
    }

    [Fact]
    public void R5_the_slug_comes_from_the_english_name_with_a_numeric_suffix_when_taken()
    {
        Assert.Equal("pvc-plain-door", ProductSlug.Make("PVC Plain Door", []));
        Assert.Equal("wpc-luxury-door", ProductSlug.Make("  WPC  Luxury Door ", []));
        Assert.Equal("pvc-plain-door-2", ProductSlug.Make("PVC Plain Door", ["pvc-plain-door"]));
        Assert.Equal("pvc-plain-door-3", ProductSlug.Make("PVC Plain Door", ["pvc-plain-door", "pvc-plain-door-2"]));
        Assert.Matches("^product-[0-9a-f]{6}$", ProductSlug.Make("باب", []));
        Assert.True(ProductSlug.IsValid(ProductSlug.Make(new string('a', 200), [])));
        Assert.True(ProductSlug.Make(new string('a', 200), ["x"]).Length <= ProductSlug.MaxLength);
    }
}
