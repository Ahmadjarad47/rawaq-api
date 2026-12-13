using System.Globalization;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27 R15: the day and the half-day of a visit as words of the message language (<c>الأحد 2026-12-20</c> / <c>Sunday 2026-12-20</c>, <c>صباحاً</c> / <c>morning</c>).</summary>
internal static class TrackingVisitText
{
    private static readonly string[] ArabicDays = ["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"];

    public static string Date(DateOnly date, string lang) =>
        (lang == "en" ? date.DayOfWeek.ToString() : ArabicDays[(int)date.DayOfWeek]) + " " + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Window(JobWindow window, string lang) => (window, lang) switch
    {
        (JobWindow.Am, "en") => "morning",
        (JobWindow.Pm, "en") => "afternoon",
        (JobWindow.Am, _) => "صباحاً",
        _ => "مساءً",
    };
}
