namespace Rawaq.Infrastructure.Seeding;

/// <summary>One stock item to seed (ported from the front end <c>seedStock()</c>): <c>Number</c> is 1..14 (k1..k14), <c>Qty</c> the balance it must end with.</summary>
public sealed record StockSeed(int Number, string Name, string Category, string Unit, decimal Qty, decimal Min, decimal Cost, string? Supplier, string? MaterialKey, int? LeadDays = null);

/// <summary>One line of a seed BOM: the stock item (1..14), the quantity per door, the waste percentage and the product colour it is limited to (null = every colour).</summary>
public sealed record BomLineSeed(int StockNumber, decimal QtyPerDoor, decimal WastePct, string? Color = null);

/// <summary>The BOM lines of one product, by its position in <see cref="CatalogSeedCatalog.Products"/> (0..9).</summary>
public sealed record BomLinesSeed(int ProductIndex, IReadOnlyList<BomLineSeed> Lines);

/// <summary>One seed voucher: <c>OrderNumber</c> is the seed order (1..28), <c>DayOffset</c> days from today, the lines are (stock number, quantity).</summary>
public sealed record VoucherSeed(int Number, int OrderNumber, int DayOffset, IReadOnlyList<(int StockNumber, decimal Qty)> Lines, bool Issued, string? IssuedBy);

/// <summary>One seed purchase order. <c>Status</c> is <c>draft</c>, <c>sent</c> or <c>received</c>.</summary>
public sealed record PurchaseOrderSeed(int Number, string Supplier, int DayOffset, int ExpectedDayOffset, IReadOnlyList<(int StockNumber, decimal Qty, decimal UnitCost)> Lines, string Status, string? Notes);

/// <summary>
/// The development inventory of part 07 (spec 07 section 6), ported from the front end: the 14 stock items of <c>seedStock()</c>, the BOM lines of <c>seedBoms()</c>, the three vouchers of
/// <c>seedVouchers()</c> and the three purchase orders of <c>seedPurchaseOrders()</c>.
/// </summary>
public static class InventorySeedCatalog
{
    public static IReadOnlyList<StockSeed> Items { get; } =
    [
        new(1, "بروفايل PVC أبيض", "profile", "متر", 1850, 600, 1.4m, "الخليج للبلاستيك", "profile_white", 5),
        new(2, "بروفايل PVC رمادي", "profile", "متر", 420, 500, 1.55m, "الخليج للبلاستيك", "profile_grey", 5),
        new(3, "لوح WPC خام 2.4م", "board", "لوح", 140, 60, 14.5m, "شنغهاي WPC", "board_wpc", 12),
        new(4, "فيلم تكسية جوزي", "finish", "متر", 0, 150, 2.9m, "ديكور بلس", "film_walnut", 7),
        new(5, "فيلم تكسية بلوط", "finish", "متر", 260, 150, 2.9m, "ديكور بلس", "film_oak", 7),
        new(6, "فيلم تكسية أسود", "finish", "متر", 95, 120, 3.1m, "ديكور بلس", "film_black", 7),
        new(7, "مفصلات ستانلس", "hardware", "قطعة", 980, 400, 0.65m, "أدوات الشرق", "hinges", 4),
        new(8, "قفل باب داخلي", "hardware", "قطعة", 310, 200, 3.2m, "أدوات الشرق", "lock", 4),
        new(9, "مقبض ألمنيوم", "hardware", "قطعة", 55, 150, 2.4m, "أدوات الشرق", "handle", 6),
        new(10, "زجاج مقسّى 6مم", "glass", "م²", 48, 30, 9.8m, "زجاج الكويت", "glass", 5),
        new(11, "حشوة عازلة رغوية", "board", "لتر", 220, 80, 1.9m, null, null),
        new(12, "غراء صناعي", "finish", "كجم", 64, 40, 3.5m, null, null),
        new(13, "كرتون تغليف", "packaging", "قطعة", 520, 200, 0.55m, null, null),
        new(14, "شريط حافة PVC", "finish", "متر", 3400, 1000, 0.18m, null, "edge", 3),
    ];

    private static BomLineSeed L(int stock, decimal qty, decimal waste = 5m) => new(stock, qty, waste);

    public static IReadOnlyList<BomLinesSeed> Boms => [.. BaseBoms.Select(b => new BomLinesSeed(b.ProductIndex, ColourLines(b)))];

    private static readonly IReadOnlyList<BomLinesSeed> BaseBoms =
    [
        new(0, [L(1, 9.4m), L(14, 5.4m), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(11, 1.6m), L(12, 0.25m), L(13, 1, 0)]),
        new(1, [L(1, 9.4m), L(14, 5.4m), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(11, 1.6m), L(12, 0.35m), L(13, 1, 0)]),
        new(2, [L(2, 9.4m), L(14, 5.4m), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(11, 1.6m), L(12, 0.4m), L(6, 4.2m), L(13, 1, 0)]),
        new(3, [L(3, 1, 6), L(5, 4.6m), L(14, 5.4m), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(12, 0.3m), L(13, 1, 0)]),
        new(4, [L(3, 1, 8), L(5, 4.8m), L(14, 5.4m), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(12, 0.4m), L(13, 1, 0)]),
        new(5, [L(3, 1.2m, 7), L(4, 5.4m), L(14, 6), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(12, 0.45m), L(13, 1, 0)]),
        new(6, [L(3, 1.4m, 8), L(6, 6), L(14, 6.4m), L(7, 4, 0), L(8, 1, 0), L(12, 0.55m), L(11, 2.2m), L(13, 1, 0)]),
        new(7, [L(3, 1.3m, 8), L(5, 5.6m), L(14, 6), L(9, 2, 0), L(12, 0.5m), L(13, 1, 0)]),
        new(8, [L(3, 1.5m, 9), L(4, 6.4m), L(14, 6.4m), L(7, 4, 0), L(8, 1, 0), L(9, 1, 0), L(12, 0.7m), L(11, 2.6m), L(13, 1, 0)]),
        new(9, [L(3, 0.8m, 7), L(10, 0.9m, 12), L(6, 3.2m), L(14, 5.4m), L(7, 3, 0), L(8, 1, 0), L(9, 1, 0), L(12, 0.5m), L(13, 1, 0)]),
    ];

    private static readonly string[] FilmColors = ["walnut", "oak", "black"];

    /// <summary>
    /// Part 12 section 6, the front end <c>materialUsage</c> colour rule: the film line becomes one line per film colour the product offers (walnut stock 4, oak 5, black 6, the
    /// product's own film qty and waste); on a PVC product (index 0 to 2) the profile line becomes <c>profile_grey</c> (stock 2) for <c>lightgrey</c> and <c>profile_white</c> (stock 1)
    /// for every other colour. Every other line keeps <c>color = null</c>.
    /// </summary>
    private static List<BomLineSeed> ColourLines(BomLinesSeed bom)
    {
        var colors = CatalogSeedCatalog.Products[bom.ProductIndex].Colors;
        var film = new[] { 4, 5, 6 };
        var result = new List<BomLineSeed>();
        foreach (var line in bom.Lines)
        {
            if (Array.IndexOf(film, line.StockNumber) >= 0)
            {
                result.AddRange(FilmColors.Where(colors.Contains).Select(c => line with { StockNumber = 4 + Array.IndexOf(FilmColors, c), Color = c }));
            }
            else if (bom.ProductIndex <= 2 && line.StockNumber is 1 or 2)
            {
                result.AddRange(colors.Select(c => line with { StockNumber = c == "lightgrey" ? 2 : 1, Color = c }));
            }
            else
            {
                result.Add(line);
            }
        }

        return result;
    }

    /// <summary>
    /// The vouchers of <c>seedVouchers()</c>: ISS-0007 and ISS-0008 issued, ISS-0009 a draft. The front end seed has moves only for the first line of ISS-0008 (<c>seedMoves()</c>); the
    /// seed here posts a move for every issued line so the ledger keeps its invariant.
    /// </summary>
    public static IReadOnlyList<VoucherSeed> Vouchers { get; } =
    [
        new(7, 4, -4, [(4, 120m)], true, "مستودع"),
        new(8, 6, -3, [(9, 80m), (7, 160m)], true, "مستودع"),
        new(9, 11, 0, [(3, 12m), (5, 40m)], false, null),
    ];

    public static IReadOnlyList<PurchaseOrderSeed> PurchaseOrders { get; } =
    [
        new(1, "الخليج للبلاستيك", -20, -13, [(2, 400m, 1.55m)], "received", "تم الاستلام كاملاً"),
        new(2, "أدوات الشرق", -5, 2, [(9, 250m, 2.4m), (8, 200m, 3.2m)], "sent", null),
        new(3, "ديكور بلس", -1, 6, [(4, 300m, 2.9m), (6, 145m, 3.1m)], "draft", null),
    ];

    /// <summary>The manual moves of <c>seedMoves()</c> (m1 and m2): (stock number, kind, quantity, day offset, reference, note).</summary>
    public static IReadOnlyList<(int StockNumber, string Kind, decimal Qty, int DayOffset, string? Ref, string? Note)> ManualMoves { get; } =
    [
        (1, "in", 1000m, -14, "PO-0012", "استلام مورد"),
        (3, "in", 80m, -9, "PO-0013", null),
    ];

    /// <summary>The day the opening balances are dated: older than every other move.</summary>
    public const int OpeningDayOffset = -30;
}
