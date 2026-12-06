using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.MasterData;

/// <summary>R1, R3, R4 and R8: lookup input rules, the fields each kind keeps, immutable kind and code, and code generation.</summary>
public sealed class LookupTests
{
    private static LookupDraft Color(string? code = "teal", string hex = "#008080") =>
        new(LookupKinds.DoorColor, code, "تركواز", "Teal", true, 1, Hex: hex);

    [Fact]
    public void R1_the_arabic_name_is_required_and_the_code_must_have_the_documented_shape()
    {
        Assert.Equal(LookupErrors.NameRequired, Lookup.Validate(Color() with { NameAr = "  " }).Error);
        Assert.Equal(LookupErrors.NameRequired, Lookup.Validate(Color() with { NameAr = new string('ا', 81) }).Error);
        Assert.Equal(LookupErrors.NameInvalid, Lookup.Validate(Color() with { NameEn = new string('a', 81) }).Error);
        Assert.Equal(LookupErrors.CodeInvalid, Lookup.Validate(Color("-bad")).Error);
        Assert.Equal(LookupErrors.CodeInvalid, Lookup.Validate(Color("has space")).Error);
        Assert.Equal(LookupErrors.CodeInvalid, Lookup.Validate(Color(new string('a', 41))).Error);
        Assert.Equal(LookupErrors.CodeInvalid, Lookup.Validate(Color("عربي")).Error);
        Assert.True(Lookup.Validate(Color("A_b-9")).IsSuccess);
        Assert.True(Lookup.Validate(Color(null)).IsSuccess);
        Assert.Equal(LookupErrors.OrderInvalid, Lookup.Validate(Color() with { Order = -1 }).Error);
        Assert.Equal(LookupErrors.KindInvalid, Lookup.Validate(Color() with { Kind = "doorColor" }).Error);
    }

    [Theory]
    [InlineData("#abc")]
    [InlineData("123456")]
    [InlineData("#12345g")]
    [InlineData("")]
    public void R4_a_colour_needs_a_six_digit_hex(string hex) =>
        Assert.Equal(LookupErrors.HexInvalid, Lookup.Validate(Color(hex: hex)).Error);

    [Fact]
    public void R4_each_kind_checks_its_own_field()
    {
        Assert.Equal(LookupErrors.MaterialInvalid, Lookup.Validate(new(LookupKinds.DoorType, "x", "ن", null, true, 1, Material: "wood")).Error);
        Assert.True(Lookup.Validate(new(LookupKinds.DoorType, "x", "ن", null, true, 1, Material: "WPVC")).IsSuccess);
        Assert.Equal(LookupErrors.ShapeInvalid, Lookup.Validate(new(LookupKinds.DoorFamily, "x", "ن", null, true, 1, Shape: "round")).Error);
        Assert.True(Lookup.Validate(new(LookupKinds.DoorFamily, "x", "ن", null, true, 1, Shape: "glass")).IsSuccess);
        Assert.Equal(LookupErrors.PriceInvalid, Lookup.Validate(new(LookupKinds.Accessory, "x", "ن", null, true, 1, Price: -0.001m, AccKind: "lock")).Error);
        Assert.Equal(LookupErrors.PriceInvalid, Lookup.Validate(new(LookupKinds.Accessory, "x", "ن", null, true, 1, Price: 1.2345m, AccKind: "lock")).Error);
        Assert.Equal(LookupErrors.PriceInvalid, Lookup.Validate(new(LookupKinds.Accessory, "x", "ن", null, true, 1, AccKind: "lock")).Error);
        Assert.Equal(LookupErrors.AccKindInvalid, Lookup.Validate(new(LookupKinds.Accessory, "x", "ن", null, true, 1, Price: 0m, AccKind: "magic")).Error);
        Assert.True(Lookup.Validate(new(LookupKinds.Accessory, "x", "ن", null, true, 1, Price: 0m, AccKind: "other")).IsSuccess);
        Assert.Equal(LookupErrors.CategoryInvalid, Lookup.Validate(new(LookupKinds.CheckItem, "x", "ن", null, true, 1)).Error);
        Assert.Equal(LookupErrors.IconInvalid, Lookup.Validate(new(LookupKinds.Sector, "x", "ن", null, true, 1, Icon: new string('i', 31))).Error);
        Assert.True(Lookup.Validate(new(LookupKinds.CustomerType, "x", "ن", null, true, 1)).IsSuccess);
    }

    [Fact]
    public void A_lookup_keeps_only_the_fields_of_its_kind()
    {
        var draft = Color() with { Price = 5m, AccKind = "lock", Material = "PVC", Category = "surface", Icon = "villa", Types = ["PVC"] };

        var lookup = Lookup.Create(draft, "teal").Value;

        Assert.Equal("#008080", lookup.Hex);
        Assert.Null(lookup.Price);
        Assert.Null(lookup.AccKind);
        Assert.Null(lookup.Material);
        Assert.Null(lookup.Category);
        Assert.Null(lookup.DoorTypes);
        Assert.Null(lookup.Icon);
        Assert.Null(lookup.GlassOnly);
    }

    [Fact]
    public void A_check_item_keeps_distinct_trimmed_door_types_and_an_empty_list_means_every_door()
    {
        var item = Lookup.Create(new(LookupKinds.CheckItem, "c", "بند", null, true, 1, Category: " surface ", Types: ["PVC", " PVC ", "", "WPVC"]), "c").Value;
        var all = Lookup.Create(new(LookupKinds.CheckItem, "d", "بند", null, true, 1, Category: "surface"), "d").Value;

        Assert.Equal("surface", item.Category);
        Assert.Equal(["PVC", "WPVC"], item.DoorTypes!);
        Assert.Empty(all.DoorTypes!);
    }

    [Fact]
    public void An_accessory_flags_default_to_false_when_missing()
    {
        var accessory = Lookup.Create(new(LookupKinds.Accessory, "a", "إكسسوار", null, true, 1, Price: 3m, AccKind: "frame"), "a").Value;

        Assert.False(accessory.GlassOnly);
        Assert.False(accessory.DefaultOn);
        Assert.Equal(3m, accessory.Price);
    }

    [Fact]
    public void R3_the_kind_and_code_never_change_on_update_and_a_missing_code_is_allowed()
    {
        var lookup = Lookup.Create(Color(), "teal").Value;

        Assert.Equal(LookupErrors.CodeImmutable, lookup.Update(Color("other")).Error);
        Assert.Equal(LookupErrors.CodeImmutable, lookup.Update(Color() with { Kind = LookupKinds.Sector }).Error);
        Assert.True(lookup.Update(Color(null, "#111111") with { NameAr = "جديد", Active = false, Order = 7 }).IsSuccess);
        Assert.Equal("#111111", lookup.Hex);
        Assert.Equal("جديد", lookup.NameAr);
        Assert.False(lookup.Active);
        Assert.Equal(7, lookup.SortOrder);
        Assert.Equal("teal", lookup.Code);
    }

    [Fact]
    public void Create_refuses_an_invalid_draft_or_code()
    {
        Assert.Equal(LookupErrors.HexInvalid, Lookup.Create(Color(hex: "x"), "teal").Error);
        Assert.Equal(LookupErrors.CodeInvalid, Lookup.Create(Color(), "bad code").Error);
    }

    [Fact]
    public void R8_the_code_is_made_from_the_english_name_then_the_arabic_one_with_a_numeric_suffix_when_taken()
    {
        Assert.Equal("dark-oak", LookupCode.Make(["Dark Oak", "بلوط"], []));
        Assert.Equal("dark-oak-2", LookupCode.Make(["Dark Oak"], ["dark-oak"]));
        Assert.Equal("dark-oak-3", LookupCode.Make(["Dark Oak"], ["dark-oak", "dark-oak-2"]));
        Assert.Equal("walnut-2", LookupCode.Make([null, "Walnut"], ["walnut"]));
        Assert.Equal("x-y-z", LookupCode.Make(["  X / Y / Z  "], []));
        Assert.Equal(24, LookupCode.Make([new string('a', 60)], []).Length);
        Assert.Matches("^x[0-9a-f]{5}$", LookupCode.Make(["بلوط"], []));
        Assert.True(LookupCode.IsValid(LookupCode.Make(["Showroom / dealer"], [])));
    }
}
