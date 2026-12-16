using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.UnitTests.Catalog;

/// <summary>Spec 28 section 2.1 and R6, R7, R9: the media row's shape, the storage keys and the variant names.</summary>
public sealed class ProductMediaTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    private static readonly string Hash = new string('a', 56) + "0123abcd";

    private static ProductMediaDraft Photo(string? color = "white", bool isCover = false) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), MediaKind.Photo, color, isCover, 0, "باب أبيض", "White door", null, Hash, "door.jpg", 250_000, 1200, 1600, null, null);

    private static ProductMediaDraft Model(string? tint = "Panel") =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), MediaKind.Model, null, false, 1, null, null, tint, Hash, "door.glb", 4_000_000, null, null, 120_000, 3);

    private static IReadOnlyList<string> FailedRules(Result result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("Media.Invalid", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        return Assert.IsAssignableFrom<IReadOnlyList<string>>(result.Error.Extensions!["failedRules"]);
    }

    [Fact]
    public void Create_photo_with_colour_is_valid()
    {
        var draft = Photo(" white ", isCover: true);

        var media = ProductMedia.Create(draft).Value;

        Assert.Equal(draft.Id, media.Id);
        Assert.Equal(draft.ProductId, media.ProductId);
        Assert.Equal(MediaKind.Photo, media.Kind);
        Assert.Equal("white", media.Color);
        Assert.True(media.IsCover);
        Assert.Equal(1200, media.Width);
        Assert.Equal(1600, media.Height);
        Assert.Equal("aaaaaaaa", media.Hash8);
        Assert.True(media.IsLive);
    }

    [Fact]
    public void Create_model_with_colour_fails_Media_Invalid() =>
        Assert.Contains("color", FailedRules(ProductMedia.Create(Model() with { Color = "white" })));

    [Fact]
    public void Create_model_as_cover_fails_Media_Invalid() =>
        Assert.Contains("isCover", FailedRules(ProductMedia.Create(Model() with { IsCover = true })));

    [Fact]
    public void Create_model_without_colour_is_valid()
    {
        var media = ProductMedia.Create(Model()).Value;

        Assert.Equal(MediaKind.Model, media.Kind);
        Assert.Null(media.Color);
        Assert.Equal("Panel", media.TintMaterial);
        Assert.Equal(120_000, media.Triangles);
    }

    [Fact]
    public void Alt_longer_than_150_fails()
    {
        var rules = FailedRules(ProductMedia.Create(Photo() with { AltAr = new string('ب', 151), AltEn = new string('a', 151) }));

        Assert.Contains("altAr", rules);
        Assert.Contains("altEn", rules);
        Assert.True(ProductMedia.Validate(Photo() with { AltAr = new string('ب', 150) }).IsSuccess);
    }

    [Fact]
    public void Tint_on_photo_fails() =>
        Assert.Contains("tintMaterial", FailedRules(ProductMedia.Create(Photo() with { TintMaterial = "Panel" })));

    [Fact]
    public void Tint_longer_than_64_fails()
    {
        Assert.Contains("tintMaterial", FailedRules(ProductMedia.Create(Model(new string('m', 65)))));
        Assert.True(ProductMedia.Validate(Model(new string('m', 64))).IsSuccess);
    }

    [Fact]
    public void The_row_shape_rules_are_checked()
    {
        var rules = FailedRules(ProductMedia.Validate(Photo() with { Hash = "ABC", OriginalName = " ", Size = 0, SortOrder = 100 }));

        Assert.Equal(["hash", "originalName", "size", "sortOrder"], rules.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Edit_checks_the_same_rules_and_keeps_the_row_when_it_fails()
    {
        var photo = ProductMedia.Create(Photo()).Value;

        Assert.Contains("tintMaterial", FailedRules(photo.Edit("white", null, null, "Panel", Now, null)));
        Assert.Equal("باب أبيض", photo.AltAr);

        Assert.True(photo.Edit(" beige ", "  ", "Beige door", null, Now, null).IsSuccess);
        Assert.Equal("beige", photo.Color);
        Assert.Null(photo.AltAr);
        Assert.Equal("Beige door", photo.AltEn);
        Assert.Equal(Now, photo.UpdatedAt);

        var model = ProductMedia.Create(Model()).Value;
        Assert.Contains("color", FailedRules(model.Edit("white", null, null, null, Now, null)));
    }

    [Fact]
    public void Delete_clears_cover_and_sets_DeletedAt()
    {
        var by = Guid.CreateVersion7();
        var photo = ProductMedia.Create(Photo(isCover: true)).Value;

        photo.Delete(Now, by);

        Assert.False(photo.IsCover);
        Assert.False(photo.IsLive);
        Assert.Equal(Now, photo.DeletedAt);
        Assert.Equal(by, photo.DeletedBy);

        photo.Delete(Now.AddDays(1), null);
        Assert.Equal(Now, photo.DeletedAt);
    }

    [Fact]
    public void Delete_clears_colour()
    {
        var photo = ProductMedia.Create(Photo(color: "walnut")).Value;

        photo.Delete(Now, null);

        Assert.Null(photo.Color);
    }

    [Fact]
    public void A_deleted_row_cannot_be_edited_made_the_cover_or_moved()
    {
        var photo = ProductMedia.Create(Photo(color: "walnut", isCover: true)).Value;
        photo.Delete(Now, null);

        Assert.Throws<InvalidOperationException>(() => photo.Edit("walnut", null, null, null, Now.AddHours(1), null));
        Assert.Throws<InvalidOperationException>(() => photo.SetCover(true, Now.AddHours(1), null));
        Assert.Throws<InvalidOperationException>(() => photo.SetCover(false, Now.AddHours(1), null));
        Assert.Throws<InvalidOperationException>(() => photo.MoveTo(3, Now.AddHours(1), null));

        Assert.Null(photo.Color);
        Assert.False(photo.IsCover);
        Assert.Equal(0, photo.SortOrder);
        Assert.Equal(Now, photo.UpdatedAt);
    }

    [Fact]
    public void A_model_cannot_be_made_the_cover()
    {
        var model = ProductMedia.Create(Model()).Value;

        Assert.Throws<InvalidOperationException>(() => model.SetCover(true, Now, null));
    }

    [Fact]
    public void Cover_and_order_move()
    {
        var photo = ProductMedia.Create(Photo()).Value;

        photo.SetCover(true, Now, null);
        photo.MoveTo(7, Now, null);

        Assert.True(photo.IsCover);
        Assert.Equal(7, photo.SortOrder);
        Assert.Throws<ArgumentOutOfRangeException>(() => photo.MoveTo(100, Now, null));
    }

    [Fact]
    public void Keys_are_lower_case_without_dashes_in_guids()
    {
        var p = Guid.CreateVersion7();
        var m = Guid.CreateVersion7();

        Assert.Equal($"catalog/{p:N}/{m:N}/960.webp", ProductMediaKeys.For(p, m, MediaVariant.W960));
        Assert.Equal($"catalog/{p:N}/{m:N}", ProductMediaKeys.Prefix(p, m));
        Assert.StartsWith(ProductMediaKeys.Root, ProductMediaKeys.For(p, m, MediaVariant.Model), StringComparison.Ordinal);
        Assert.Matches("^[a-z0-9][a-z0-9/._-]*$", ProductMediaKeys.For(p, m, MediaVariant.Jpg1600));
    }

    [Fact]
    public void Variant_parse_round_trips()
    {
        foreach (var variant in Enum.GetValues<MediaVariant>())
        {
            Assert.Equal(variant, MediaVariants.Parse(MediaVariants.FileName(variant)));
        }

        Assert.Null(MediaVariants.Parse("x.png"));
        Assert.Null(MediaVariants.Parse("960.WEBP"));
    }

    [Fact]
    public void Variants_have_their_names_types_and_kinds()
    {
        Assert.Equal(["480.webp", "960.webp", "1600.webp", "1600.jpg", "model.glb"], Enum.GetValues<MediaVariant>().Select(MediaVariants.FileName));
        Assert.Equal("image/webp", MediaVariants.ContentType(MediaVariant.W1600));
        Assert.Equal("image/jpeg", MediaVariants.ContentType(MediaVariant.Jpg1600));
        Assert.Equal("model/gltf-binary", MediaVariants.ContentType(MediaVariant.Model));
        Assert.Equal([MediaVariant.W480, MediaVariant.W960, MediaVariant.W1600, MediaVariant.Jpg1600], MediaVariants.For(MediaKind.Photo));
        Assert.Equal([MediaVariant.Model], MediaVariants.For(MediaKind.Model));
    }

    [Fact]
    public void Unknown_variant_or_kind_throws_instead_of_falling_back_to_a_content_type()
    {
        Assert.Equal("image/webp", MediaVariants.ContentType(MediaVariant.W480));
        Assert.Equal("image/webp", MediaVariants.ContentType(MediaVariant.W960));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaVariants.ContentType((MediaVariant)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaVariants.FileName((MediaVariant)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaVariants.For((MediaKind)99));
    }
}
