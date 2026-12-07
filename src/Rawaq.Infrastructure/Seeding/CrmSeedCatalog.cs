using Rawaq.Domain.Crm;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>One customer to seed (ported from the front end seedCustomers()); <c>Number</c> is 1..12 (c1..c12).</summary>
public sealed record CustomerSeed(int Number, string Name, string Type, string Phone, string? Email, string City, CustomerStatus Status, int CreatedDaysAgo);

/// <summary>One contact to seed (t1..t5).</summary>
public sealed record ContactSeed(int Number, string Name, string Phone, string? Role, string? Company, int CreatedDaysAgo);

/// <summary>One activity line to seed; <c>HoursAgo</c> counts back from the moment of seeding.</summary>
public sealed record ActivitySeed(ActivityKind Kind, string Text, string TextEn, int HoursAgo);

/// <summary>
/// The development data of part 04 (spec 04 section 6), ported from the front end seed: 12 customers (c12 is inactive), 5 contacts and 4 activity
/// lines (the old <c>pay</c> kind is <c>payment</c>). The ids are fixed so the orders part can link its seed orders to the same customers.
/// </summary>
public static class CrmSeedCatalog
{
    /// <summary>The fixed id of customer c<paramref name="number"/> (1..12).</summary>
    public static Guid CustomerId(int number) => new($"01900000-0000-7000-8000-{0x100 + number:x12}");

    /// <summary>The fixed id of contact t<paramref name="number"/> (1..5).</summary>
    public static Guid ContactId(int number) => new($"01900000-0000-7000-8000-{0x200 + number:x12}");

    public static IReadOnlyList<CustomerSeed> Customers { get; } =
    [
        new(1, "شركة الخليج للمقاولات", "contractor", "+965 2245 1100", "info@gulf-contracting.example", "الكويت", CustomerStatus.Active, 300),
        new(2, "مجموعة الدار العقارية", "developer", "+965 2299 7788", "projects@aldar.example", "حولي", CustomerStatus.Active, 280),
        new(3, "معرض النخيل للأبواب", "showroom", "+965 2431 6677", null, "الفروانية", CustomerStatus.Active, 240),
        new(4, "فهد محمد العجمي", "individual", "+965 9912 3456", null, "صباح السالم", CustomerStatus.Active, 200),
        new(5, "شركة البناء الحديث", "contractor", "+965 2262 4455", null, "الجهراء", CustomerStatus.Active, 190),
        new(6, "مؤسسة الواحة للمقاولات", "contractor", "+965 2234 9090", null, "الأحمدي", CustomerStatus.Active, 150),
        new(7, "سارة عبدالله الرشيد", "individual", "+965 6655 2211", null, "مشرف", CustomerStatus.Active, 120),
        new(8, "برج السالمية للتطوير", "developer", "+965 2573 1020", null, "السالمية", CustomerStatus.Active, 100),
        new(9, "معرض الفجر للديكور", "showroom", "+965 2471 8800", null, "الري", CustomerStatus.Active, 80),
        new(10, "يوسف خالد المطيري", "individual", "+965 5544 7788", null, "القرين", CustomerStatus.Active, 60),
        new(11, "شركة المدينة الذكية", "developer", "+965 2208 5566", null, "الكويت", CustomerStatus.Active, 40),
        new(12, "ورشة الإتقان", "contractor", "+965 2390 1212", null, "الشويخ", CustomerStatus.Inactive, 30),
    ];

    public static IReadOnlyList<ContactSeed> Contacts { get; } =
    [
        new(1, "أبو سلطان", "+965 9988 1234", "مشرف موقع", "شركة الخليج للمقاولات", 90),
        new(2, "م. هدى الكندري", "+965 6677 8899", "مهندسة مشاريع", "مجموعة الدار العقارية", 70),
        new(3, "ناصر السعيد", "+965 5522 3344", "مندوب مورد", "ديكور بلس", 50),
        new(4, "جاسم الفضلي", "+965 9900 4455", "فني تركيب", null, 40),
        new(5, "بدر الهاجري", "+965 6612 7788", "مورد زجاج", "زجاج الكويت", 20),
    ];

    public static IReadOnlyList<ActivitySeed> Activities { get; } =
    [
        new(ActivityKind.Order, "طلب جديد ORD-2026-00028", "New order ORD-2026-00028", 1),
        new(ActivityKind.Stage, "ORD-2026-00021 انتقل إلى فحص الجودة", "ORD-2026-00021 moved to Quality check", 4),
        new(ActivityKind.Stock, "سند صرف ISS-0009 (مسودة)", "Issue voucher ISS-0009 (draft)", 20),
        new(ActivityKind.Payment, "دفعة جديدة على ORD-2026-00017", "New payment on ORD-2026-00017", 30),
    ];
}
