namespace Rawaq.Infrastructure.Seeding;

/// <summary>One product to seed (ported from the front end seedProducts()).</summary>
public sealed record ProductSeed(
    string Type, string Family, string Name, string NameEn, int Width, int Height, decimal Price, string[] Colors, string? Description = null);

/// <summary>The process minutes of one product BOM header (ported from the front end seedBoms()).</summary>
public sealed record BomHeaderSeed(int ProductIndex, decimal Cutting, decimal Assembly, decimal Finishing, decimal Packing);

/// <summary>
/// The catalog every system starts with (spec 03 section 7): the ten products, always (the public site needs a catalog from the first start),
/// and for development the ten cost profiles (material 42% and labour 16% of the price, overhead 8%) and the ten BOM headers (the minutes only;
/// the lines come with the stock items in part 07).
/// </summary>
public static class CatalogSeedCatalog
{
    public const decimal MaterialShare = 0.42m;
    public const decimal LaborShare = 0.16m;
    public const decimal OverheadPct = 8m;

    public static IReadOnlyList<ProductSeed> Products { get; } =
    [
        new("PVC", "plain", "باب PVC سادة", "PVC Plain Door", 90, 210, 38m, ["white", "lightgrey", "beige"], "باب داخلي اقتصادي مقاوم للرطوبة"),
        new("PVC", "engraved", "باب PVC محفور", "PVC Engraved Door", 90, 210, 46m, ["white", "beige", "oak"]),
        new("PVC", "modern", "باب PVC مودرن", "PVC Modern Door", 90, 210, 52m, ["white", "lightgrey", "black", "walnut"]),
        new("WPVC", "plain", "باب WPC سادة", "WPC Plain Door", 90, 210, 64m, ["white", "beige", "oak", "walnut"], "مقاوم للماء والنمل الأبيض"),
        new("WPVC", "engraved", "باب WPC محفور", "WPC Engraved Door", 90, 210, 78m, ["white", "oak", "walnut"]),
        new("WPVC", "modern", "باب WPC مودرن", "WPC Modern Door", 100, 220, 89m, ["lightgrey", "black", "walnut", "oak"]),
        new("WPVC", "concealed", "باب WPC مخفي", "WPC Concealed Door", 90, 230, 112m, ["white", "lightgrey", "black"]),
        new("WPVC", "sliding", "باب WPC سحاب", "WPC Sliding Door", 100, 220, 125m, ["white", "oak", "black"]),
        new("WPVC", "luxury", "باب WPC فاخر", "WPC Luxury Door", 100, 230, 168m, ["walnut", "oak", "black"]),
        new("WPVC", "glass", "باب WPC زجاج", "WPC Glass Door", 90, 210, 98m, ["white", "lightgrey", "black"]),
    ];

    /// <summary>Minutes (cutting, assembly, finishing, packing) per product, in the order of <see cref="Products"/>.</summary>
    public static IReadOnlyList<BomHeaderSeed> BomHeaders { get; } =
    [
        new(0, 18, 30, 10, 6),
        new(1, 18, 34, 18, 6),
        new(2, 18, 34, 22, 6),
        new(3, 22, 28, 16, 6),
        new(4, 22, 32, 30, 6),
        new(5, 26, 34, 26, 8),
        new(6, 32, 48, 34, 10),
        new(7, 28, 40, 24, 10),
        new(8, 34, 52, 48, 12),
        new(9, 30, 44, 22, 10),
    ];
}
