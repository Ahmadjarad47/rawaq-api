using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Seeding;

/// <summary>One production station of the line (the front end <c>seedStations()</c>).</summary>
public sealed record StationSeed(int Number, string Name, string NameEn, StationKind Kind, int DoorsPerDay);

/// <summary>One delivery or installation team (<c>seedTeams()</c>).</summary>
public sealed record TeamSeed(int Number, string Name, string NameEn, TeamKind Kind, IReadOnlyList<string> Members);

/// <summary>One job (<c>seedJobs()</c>; <c>MovedFromDays</c> puts the job first on an earlier day and moves it, so it is done late, part 24): the order by its seed number (1..28), the team by its number (tm1..tm4), <c>DayOffset</c> days from today (a working day is picked, see the seeder).</summary>
public sealed record JobSeed(int Number, int OrderNumber, TeamKind Kind, int TeamNumber, int DayOffset, JobWindow Window, JobStatus Status, string Address, string? Notes, int MovedFromDays = 0);

/// <summary>One inspection (<c>seedInspections()</c>): the order by its seed number, <c>DaysAgo</c> from today, the failed check codes, the outcome and a note. The results are the ten check items (the WPC ones only on even orders).</summary>
public sealed record InspectionSeed(int Number, int OrderNumber, int DaysAgo, string Inspector, InspectionOutcome Outcome, IReadOnlyList<string> Failed, string? Notes);

/// <summary>
/// The data of part 08 (spec 08 section 6), ported from the front end mock seeds: the four stations (always), and for development the four teams, the ten jobs and the twelve inspections, tied to
/// the seed orders of part 06 by their number.
/// </summary>
public static class OperationsSeedCatalog
{
    public static readonly IReadOnlyList<StationSeed> Stations =
    [
        new(1, "القص والتقطيع", "Cutting", StationKind.Cutting, 18),
        new(2, "التجميع", "Assembly", StationKind.Assembly, 14),
        new(3, "التشطيب والتغليف الحراري", "Finishing & lamination", StationKind.Finishing, 12),
        new(4, "التعبئة والتجهيز للشحن", "Packing", StationKind.Packing, 20),
    ];

    public static readonly IReadOnlyList<TeamSeed> Teams =
    [
        new(1, "فريق التوصيل أ", "Delivery team A", TeamKind.Delivery, ["خالد العنزي", "ناصر الهاجري"]),
        new(2, "فريق التوصيل ب", "Delivery team B", TeamKind.Delivery, ["سعود الرشيدي", "بدر المطيري"]),
        new(3, "فريق التركيب أ", "Installation team A", TeamKind.Installation, ["محمد علي", "إبراهيم حسن", "سامي نور"]),
        new(4, "فريق التركيب ب", "Installation team B", TeamKind.Installation, ["رامي يوسف", "عمر فاروق"]),
    ];

    public static readonly IReadOnlyList<JobSeed> Jobs =
    [
        new(1, 3, TeamKind.Delivery, 1, 0, JobWindow.Am, JobStatus.OnTheWay, "فيلا القرين — قطعة 4", null),
        new(2, 7, TeamKind.Delivery, 2, 0, JobWindow.Pm, JobStatus.Planned, "برج السالمية — الطابق 12", null),
        new(3, 10, TeamKind.Installation, 3, 0, JobWindow.Am, JobStatus.Planned, "مجمع الري — مبنى ب", null),
        new(4, 13, TeamKind.Installation, 4, 1, JobWindow.Am, JobStatus.Planned, "شاليه الخيران", null),
        new(5, 15, TeamKind.Delivery, 1, 1, JobWindow.Pm, JobStatus.Planned, "مدرسة الجهراء", "التنسيق مع حارس البوابة"),
        new(6, 19, TeamKind.Delivery, 2, 2, JobWindow.Am, JobStatus.Planned, "عمارة حولي", null),
        new(7, 22, TeamKind.Installation, 3, 2, JobWindow.Pm, JobStatus.Planned, "فيلا مشرف", null),
        new(8, 4, TeamKind.Delivery, 1, -1, JobWindow.Am, JobStatus.Failed, "مستشفى الأحمدي", "الموقع مغلق — إعادة جدولة"),
        new(9, 6, TeamKind.Delivery, 2, -2, JobWindow.Pm, JobStatus.Done, "مكاتب شرق", null, MovedFromDays: 2),
        new(10, 1, TeamKind.Installation, 4, -3, JobWindow.Am, JobStatus.Done, "قسائم صباح السالم", null),
    ];

    /// <summary>The check items of the front end <c>ALL_ITEMS</c> (the master data of part 02 seeds the same codes).</summary>
    public static readonly IReadOnlyList<string> CheckItems =
        ["dim-size", "dim-square", "surf-clean", "fin-color", "hw-hinges", "pack-wrap", "pvc-seam", "pvc-thick", "wpc-core", "wpc-swell"];

    public static readonly IReadOnlyList<InspectionSeed> Inspections =
    [
        new(1, 3, 22, "أحمد الكندري", InspectionOutcome.Pass, [], null),
        new(2, 5, 19, "أحمد الكندري", InspectionOutcome.Rework, ["surf-clean", "fin-color"], "خدوش على سطح الباب الثاني"),
        new(3, 5, 16, "أحمد الكندري", InspectionOutcome.Pass, [], null),
        new(4, 8, 14, "منى الشمري", InspectionOutcome.Pass, [], null),
        new(5, 9, 12, "منى الشمري", InspectionOutcome.Reject, ["dim-size", "dim-square", "hw-hinges"], "مقاس خاطئ — إعادة قص"),
        new(6, 9, 8, "منى الشمري", InspectionOutcome.Pass, [], null),
        new(7, 12, 9, "أحمد الكندري", InspectionOutcome.Rework, ["hw-hinges"], "إعادة حفر مواضع المفصلات"),
        new(8, 12, 6, "أحمد الكندري", InspectionOutcome.Pass, [], null),
        new(9, 14, 5, "منى الشمري", InspectionOutcome.Pass, [], null),
        new(10, 16, 3, "منى الشمري", InspectionOutcome.Rework, ["pvc-seam", "surf-clean"], "فراغ في التحام الحافة"),
        new(11, 18, 2, "أحمد الكندري", InspectionOutcome.Pass, [], null),
        new(12, 20, 1, "أحمد الكندري", InspectionOutcome.Pass, [], null),
    ];

    /// <summary>The check items an inspection of the order covers: every one except the WPC ones on odd orders (the front end <c>make()</c>).</summary>
    public static IReadOnlyList<string> ItemsFor(int orderNumber) =>
        [.. CheckItems.Where(i => !i.StartsWith("wpc", StringComparison.Ordinal) || orderNumber % 2 == 0)];
}
