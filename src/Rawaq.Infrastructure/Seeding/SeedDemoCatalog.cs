using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>One demo account (development only), ported from the front end <c>seedUsers()</c>.</summary>
public sealed record DemoUserSeed(
    string Email,
    string Name,
    string NameEn,
    string Phone,
    string AvatarColor,
    string RoleCode,
    UserStatus Status,
    string Department,
    string JobTitle,
    int? LastLoginDaysAgo,
    int LastLoginHour,
    int CreatedDaysAgo,
    bool Mfa = false,
    string? Notes = null,
    IReadOnlyDictionary<string, bool>? Overrides = null);

public static class SeedDemoCatalog
{
    public static IReadOnlyList<DemoUserSeed> Users { get; } =
    [
        new("owner@rawaq.example", "عبدالله المطيري", "Abdullah Al-Mutairi", "+965 9900 1001", "#1C1C1A", "owner", UserStatus.Active, "الإدارة", "المدير العام", 0, 8, 420, Mfa: true),
        new("fahad@rawaq.example", "فهد العجمي", "Fahad Al-Ajmi", "+965 9900 1002", "#3e7eb6", "manager", UserStatus.Active, "الإدارة", "مدير العمليات", 0, 7, 380, Mfa: true),
        new("noura@rawaq.example", "نورة الرشيد", "Noura Al-Rasheed", "+965 9900 1003", "#2f8a62", "sales", UserStatus.Active, "المبيعات", "مسؤولة مبيعات", 1, 16, 300),
        new("yousef@rawaq.example", "يوسف الكندري", "Yousef Al-Kandari", "+965 9900 1004", "#2f8a62", "sales", UserStatus.Active, "المبيعات", "مندوب مبيعات", 2, 13, 210,
            Overrides: new Dictionary<string, bool> { ["orders.delete"] = true }),
        new("mariam@rawaq.example", "مريم الصباح", "Mariam Al-Sabah", "+965 9900 1005", "#7a5ea8", "accountant", UserStatus.Active, "المالية", "محاسبة رئيسية", 0, 9, 350, Mfa: true),
        new("khaled@rawaq.example", "خالد الهاجري", "Khaled Al-Hajri", "+965 9900 1006", "#d69a2d", "factory", UserStatus.Active, "المصنع", "مشرف الإنتاج", 1, 6, 330),
        new("salem@rawaq.example", "سالم العنزي", "Salem Al-Enezi", "+965 9900 1007", "#d69a2d", "factory", UserStatus.Active, "المصنع", "فني مخزون", 3, 7, 250,
            Overrides: new Dictionary<string, bool> { ["stock.delete"] = false }),
        new("bader@rawaq.example", "بدر الشمري", "Bader Al-Shammari", "+965 9900 1008", "#c8493d", "installer", UserStatus.Active, "التركيب", "فني تركيب أول", 1, 18, 200),
        new("hamad@rawaq.example", "حمد الدوسري", "Hamad Al-Dosari", "+965 9900 1009", "#c8493d", "installer", UserStatus.Suspended, "التركيب", "فني تركيب", 40, 12, 180,
            Notes: "إيقاف مؤقت بانتظار تجديد الإقامة"),
        new("dana@rawaq.example", "دانة المزيني", "Dana Al-Muzaini", "+965 9900 1010", "#7b7476", "viewer", UserStatus.Active, "المشتريات", "منسقة مشتريات", 5, 10, 120),
        new("turki@rawaq.example", "تركي البلوشي", "Turki Al-Balushi", "+965 9900 1011", "#3e7eb6", "sales", UserStatus.Locked, "المبيعات", "مندوب مبيعات", 9, 11, 90),
        new("lulwa@rawaq.example", "لؤلؤة الفضلي", "Lulwa Al-Fadhli", "+965 9900 1012", "#7a5ea8", "accountant", UserStatus.Invited, "المالية", "محاسبة", null, 0, 2),
    ];
}
