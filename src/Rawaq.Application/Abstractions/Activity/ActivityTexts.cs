using System.Globalization;

namespace Rawaq.Application.Abstractions.Activity;

/// <summary>
/// The fixed catalog of activity lines (spec 04 section 4.1): one method per event, Arabic and English together, so no handler builds a sentence
/// by hand. Money is written <c>0.000 د.ك</c> / <c>0.000 KWD</c>. Each part adds its own templates here.
/// </summary>
public static class ActivityTexts
{
    public static ActivityText OrderCreated(string no) => new($"طلب جديد {no}", $"New order {no}");

    public static ActivityText OrderFromQuote(string orderNo, string quoteNo) =>
        new($"طلب جديد {orderNo} من عرض {quoteNo}", $"New order {orderNo} from quote {quoteNo}");

    public static ActivityText OrderCancelled(string no) => new($"تم إلغاء الطلب {no}", $"Order {no} cancelled");

    public static ActivityText OrderReopened(string no) => new($"تمت إعادة فتح الطلب {no}", $"Order {no} reopened");

    public static ActivityText StageChanged(string no, string stageAr, string stageEn) =>
        new($"{no} انتقل إلى {stageAr}", $"{no} moved to {stageEn}");

    public static ActivityText PaymentAdded(string no, decimal amount) =>
        new($"دفعة جديدة {Money(amount, "د.ك")} على {no}", $"New payment {Money(amount, "KWD")} on {no}");

    public static ActivityText QuoteReceived(string no, string name) =>
        new($"عرض سعر جديد {no} من {name}", $"New quote request {no} from {name}");

    public static ActivityText CustomerCreated(string name) => new($"عميل جديد: {name}", $"New customer: {name}");

    /// <summary>Money as the front end shows it: three decimals, then the currency.</summary>
    public static string Money(decimal amount, string currency) =>
        $"{amount.ToString("0.000", CultureInfo.InvariantCulture)} {currency}";
}
