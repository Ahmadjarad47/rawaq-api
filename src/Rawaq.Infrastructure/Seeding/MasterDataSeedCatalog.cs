using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>One public-site project to seed (ported from the front end DEFAULT_PROJECTS).</summary>
public sealed record SiteProjectSeed(
    string Sector, string NameAr, string NameEn, string CityAr, string CityEn, int Doors, int Year, string Family, string Color);

/// <summary>
/// The master data every system starts with (spec 02 section 7): the 50 lookups of the nine kinds with the labels, colours, prices and
/// check items of the front end seed (<c>seedLookups()</c>), the settings, and the six public-site projects. Order follows the front end.
/// </summary>
public static class MasterDataSeedCatalog
{
    private static readonly string[] Families = ["plain", "engraved", "modern", "decorative", "concealed", "sliding", "luxury", "glass"];

    private static readonly (string Ar, string En)[] FamilyLabels =
    [
        ("سادة", "Plain"), ("محفور", "Engraved"), ("مودرن", "Modern"), ("ديكور", "Decorative"),
        ("مخفي", "Concealed"), ("سحاب", "Sliding"), ("فاخر", "Luxury"), ("زجاج", "Glass"),
    ];

    /// <summary>The 50 lookups, in the order of the front end.</summary>
    public static IReadOnlyList<LookupDraft> Lookups { get; } = Build();

    public static SizeLimits Sizes { get; } = new(60, 120, 180, 260);

    public static IReadOnlyList<SizePreset> Presets { get; } =
        [new(80, 200), new(90, 210), new(100, 220), new(90, 230), new(120, 240)];

    public static ContactInfo Contact { get; } = new("+965 2290 0000", "96522900000", "sales@rawaq-kuwait.example");

    public static ProductionSettings Production { get; } = new([0, 1, 2, 3, 4], 8m);

    /// <summary>The engine's former constants (part 12), so no delivery estimate changes before the technician's data arrives.</summary>
    public static PlanningSettings Planning { get; } = PlanningSettings.Defaults;

    public static IReadOnlyList<SiteProjectSeed> Projects { get; } =
    [
        new("villas", "فيلا القرين", "Al-Qurain Villa", "القرين", "Al-Qurain", 24, 2026, "luxury", "walnut"),
        new("hotels", "فندق الخليج – السالمية", "Gulf Hotel – Salmiya", "السالمية", "Salmiya", 140, 2025, "modern", "oak"),
        new("clinics", "مركز النور الطبي", "Al-Noor Medical Center", "حولي", "Hawalli", 56, 2026, "glass", "white"),
        new("offices", "أبراج الشرق للمكاتب", "Sharq Office Towers", "مدينة الكويت", "Kuwait City", 210, 2025, "concealed", "lightgrey"),
        new("villas", "فلل مشرف السكنية", "Mishref Residences", "مشرف", "Mishref", 88, 2026, "engraved", "beige"),
        new("hotels", "منتجع الخيران", "Khairan Resort", "الخيران", "Khairan", 96, 2025, "sliding", "black"),
    ];

    private static List<LookupDraft> Build()
    {
        var list = new List<LookupDraft>();

        list.Add(new(LookupKinds.DoorType, "PVC", "PVC", "PVC", true, 1, Material: "PVC"));
        list.Add(new(LookupKinds.DoorType, "WPVC", "WPC", "WPC", true, 2, Material: "WPVC"));

        for (var i = 0; i < Families.Length; i++)
        {
            list.Add(new(LookupKinds.DoorFamily, Families[i], FamilyLabels[i].Ar, FamilyLabels[i].En, true, i + 1, Shape: Families[i]));
        }

        (string Code, string Ar, string En, string Hex)[] colors =
        [
            ("white", "أبيض", "White", "#f5f3ef"),
            ("lightgrey", "رمادي فاتح", "Light grey", "#c9c9c7"),
            ("beige", "بيج", "Beige", "#d9c7a6"),
            ("walnut", "جوزي", "Walnut", "#6b4a32"),
            ("oak", "بلوط", "Oak", "#b88a55"),
            ("black", "أسود", "Black", "#24211f"),
        ];
        AddAll(list, colors, (c, i) => new(LookupKinds.DoorColor, c.Code, c.Ar, c.En, true, i, Hex: c.Hex));

        (string Code, string Ar, string En, decimal Price, string Kind, bool GlassOnly, bool DefaultOn)[] accessories =
        [
            ("handle", "مقبض ألمنيوم", "Aluminium handle", 6m, "handle", false, true),
            ("lock", "قفل داخلي", "Interior lock", 8m, "lock", false, true),
            ("hinges", "طقم مفصلات ستانلس", "Stainless hinge set", 4m, "hinges", false, true),
            ("frame", "حلق وإطار (أرشيتراف)", "Frame & architrave", 22m, "frame", false, false),
            ("glass", "لوح زجاج مقسّى", "Tempered glass panel", 35m, "glass", true, false),
        ];
        AddAll(list, accessories, (a, i) => new(
            LookupKinds.Accessory, a.Code, a.Ar, a.En, true, i, Price: a.Price, AccKind: a.Kind, GlassOnly: a.GlassOnly, DefaultOn: a.DefaultOn));

        (string Code, string Ar, string En)[] customerTypes =
        [
            ("contractor", "مقاول", "Contractor"),
            ("developer", "مطوّر عقاري", "Developer"),
            ("showroom", "معرض / تاجر", "Showroom / dealer"),
            ("individual", "فرد", "Individual"),
        ];
        AddAll(list, customerTypes, (c, i) => new(LookupKinds.CustomerType, c.Code, c.Ar, c.En, true, i));

        (string Code, string Ar, string En)[] stockCategories =
        [
            ("profile", "بروفايل", "Profiles"),
            ("board", "ألواح وحشو", "Boards & fill"),
            ("hardware", "إكسسوارات", "Hardware"),
            ("glass", "زجاج", "Glass"),
            ("finish", "تشطيب", "Finishes"),
            ("packaging", "تغليف", "Packaging"),
        ];
        AddAll(list, stockCategories, (c, i) => new(LookupKinds.StockCategory, c.Code, c.Ar, c.En, true, i));

        (string Code, string Ar, string En)[] defectCategories =
        [
            ("dimension", "المقاسات", "Dimensions"),
            ("surface", "السطح", "Surface"),
            ("hardware", "الإكسسوارات", "Hardware"),
            ("finish", "التشطيب", "Finish"),
            ("packaging", "التغليف", "Packaging"),
        ];
        AddAll(list, defectCategories, (c, i) => new(LookupKinds.DefectCategory, c.Code, c.Ar, c.En, true, i));

        (string Code, string Ar, string En, string Category, string[] Types)[] checkItems =
        [
            ("dim-size", "مطابقة المقاسات (العرض × الارتفاع)", "Dimensions match order (W × H)", "dimension", []),
            ("dim-square", "استقامة الزوايا وعدم الالتواء", "Square corners, no warping", "dimension", []),
            ("surf-clean", "سطح خالٍ من الخدوش والبقع", "Surface free of scratches and stains", "surface", []),
            ("fin-color", "تطابق اللون مع الطلب", "Colour matches order", "finish", []),
            ("hw-hinges", "تثبيت المفصلات ومواضع الأقفال", "Hinges and lock bores correct", "hardware", []),
            ("pack-wrap", "التغليف والحماية للنقل", "Protective packaging for transport", "packaging", []),
            ("pvc-seam", "التحام حواف PVC بدون فراغات", "PVC edge seams sealed, no gaps", "finish", ["PVC"]),
            ("pvc-thick", "سماكة الغشاء حسب المواصفة", "Film thickness to spec", "surface", ["PVC"]),
            ("wpc-core", "كثافة قلب WPC وخلوه من الفقاعات", "WPC core density, no voids", "surface", ["WPVC"]),
            ("wpc-swell", "عدم تورم الحواف عند الاختبار", "Edges do not swell in moisture test", "finish", ["WPVC"]),
        ];
        AddAll(list, checkItems, (c, i) => new(LookupKinds.CheckItem, c.Code, c.Ar, c.En, true, i, Category: c.Category, Types: c.Types));

        (string Code, string Icon, string Ar, string En, string DescAr, string DescEn)[] sectors =
        [
            ("villas", "villa", "الفلل والمنازل", "Villas & homes", "تصاميم دافئة لغرف النوم والمعيشة", "Warm designs for bedrooms and living areas"),
            ("hotels", "hotel", "الفنادق والمنتجعات", "Hotels & resorts", "كميات كبيرة بجودة متطابقة وعزل صوتي", "Large volumes, identical quality, sound insulation"),
            ("clinics", "clinic", "العيادات والمستشفيات", "Clinics & hospitals", "أسطح سهلة التنظيف ومقاومة للرطوبة", "Easy-clean, moisture-proof surfaces"),
            ("offices", "office", "المكاتب والأبراج", "Offices & towers", "أبواب أنيقة بمقاسات موحّدة وتسليم على دفعات", "Elegant doors in standard sizes, delivered in batches"),
        ];
        AddAll(list, sectors, (s, i) => new(LookupKinds.Sector, s.Code, s.Ar, s.En, true, i, Icon: s.Icon, DescAr: s.DescAr, DescEn: s.DescEn));

        (string Code, string Ar, string En)[] lostReasons =
        [
            ("price", "السعر غالي", "Price too high"),
            ("lead-time", "المدة طويلة", "Lead time too long"),
            ("competitor", "اختار منافس", "Chose a competitor"),
            ("no-response", "ما عاد رد", "No response"),
            ("changed-mind", "لغى المشروع", "Project cancelled"),
            ("design", "ما عجبه التصميم أو الموديل", "Did not like the design or model"),
            ("other", "غير ذلك", "Other"),
        ];
        AddAll(list, lostReasons, (r, i) => new(LookupKinds.LostReason, r.Code, r.Ar, r.En, true, i + 1));

        return list;
    }

    private static void AddAll<T>(List<LookupDraft> list, T[] items, Func<T, int, LookupDraft> make)
    {
        for (var i = 0; i < items.Length; i++)
        {
            list.Add(make(items[i], i + 1));
        }
    }
}
