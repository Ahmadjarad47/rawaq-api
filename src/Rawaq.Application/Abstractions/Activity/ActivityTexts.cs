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

    public static ActivityText InvoiceIssued(string orderNo, string invoiceNo) =>
        new($"إصدار فاتورة {invoiceNo} للطلب {orderNo}", $"Invoice {invoiceNo} issued for order {orderNo}");

    public static ActivityText ProjectCreated(string no, string name) => new($"مشروع جديد {no}: {name}", $"New project {no}: {name}");

    public static ActivityText ProjectHandedOver(string no, string name) => new($"تم تسليم المشروع {no}: {name}", $"Project {no} handed over: {name}");

    public static ActivityText RetentionReleased(string no, decimal amount) =>
        new($"فك محتجزات المشروع {no} بمبلغ {Money(amount, "د.ك")}", $"Retention of project {no} released: {Money(amount, "KWD")}");

    public static ActivityText ProjectClosed(string no, string name) => new($"تم إغلاق المشروع {no}: {name}", $"Project {no} closed: {name}");

    public static ActivityText InquiryReceived(string no, string name) =>
        new($"رسالة استفسار {no} من {name}", $"Contact message {no} from {name}");

    public static ActivityText QuoteReceived(string no, string name) =>
        new($"عرض سعر جديد {no} من {name}", $"New quote request {no} from {name}");

    public static ActivityText CustomerCreated(string name) => new($"عميل جديد: {name}", $"New customer: {name}");

    public static ActivityText VoucherIssued(string no, string? orderNo) =>
        new(orderNo is null ? $"تم صرف مواد بالسند {no}" : $"تم صرف مواد بالسند {no} للطلب {orderNo}", orderNo is null ? $"Materials issued by voucher {no}" : $"Materials issued by voucher {no} for order {orderNo}");

    public static ActivityText VoucherCancelled(string no, bool wasIssued) =>
        new(wasIssued ? $"تم إلغاء سند الصرف {no} وإعادة الكميات للمخزون" : $"تم إلغاء سند الصرف {no}", wasIssued ? $"Voucher {no} cancelled, quantities returned to stock" : $"Voucher {no} cancelled");

    public static ActivityText PurchaseOrderSent(string no, string supplier) => new($"تم إرسال أمر الشراء {no} إلى {supplier}", $"Purchase order {no} sent to {supplier}");

    public static ActivityText PurchaseOrderReceived(string no) => new($"تم استلام أمر الشراء {no} وإضافة الكميات للمخزون", $"Purchase order {no} received into stock");

    public static ActivityText PurchaseOrderCancelled(string no) => new($"تم إلغاء أمر الشراء {no}", $"Purchase order {no} cancelled");

    /// <summary>A quality inspection of an order and what it decided (spec 08 R11).</summary>
    public static ActivityText InspectionRecorded(string orderNo, string outcome) => outcome switch
    {
        "pass" => new($"فحص الجودة للطلب {orderNo}: اجتاز الفحص", $"Quality inspection of {orderNo}: passed"),
        "rework" => new($"فحص الجودة للطلب {orderNo}: يحتاج إعادة عمل", $"Quality inspection of {orderNo}: needs rework"),
        _ => new($"فحص الجودة للطلب {orderNo}: مرفوض", $"Quality inspection of {orderNo}: rejected"),
    };

    /// <summary>A delivery or installation job finished (spec 08 R18).</summary>
    public static ActivityText JobCompleted(string orderNo, bool installation) => installation
        ? new($"تم تركيب الطلب {orderNo}", $"Order {orderNo} installed")
        : new($"تم توصيل الطلب {orderNo}", $"Order {orderNo} delivered");

    /// <summary>A delivery or installation job failed (spec 08 R18).</summary>
    public static ActivityText JobFailed(string orderNo, bool installation) => installation
        ? new($"تعذّر تركيب الطلب {orderNo}", $"Installation of {orderNo} failed")
        : new($"تعذّر توصيل الطلب {orderNo}", $"Delivery of {orderNo} failed");

    /// <summary>A site survey was submitted to the office (spec 21 R8).</summary>
    public static ActivityText SurveySubmitted(string no, int openings) =>
        new($"تم تقديم القياس {no} ({openings} فتحة)", $"Survey {no} submitted ({openings} openings)");

    /// <summary>A site survey was converted into one or more quotes (spec 21 R14).</summary>
    public static ActivityText SurveyConverted(string no, int quotes) =>
        new(quotes == 1 ? $"تم تحويل القياس {no} إلى عرض سعر" : $"تم تحويل القياس {no} إلى {quotes} عروض سعر", quotes == 1 ? $"Survey {no} converted into a quote" : $"Survey {no} converted into {quotes} quotes");

    /// <summary>A site survey was cancelled (spec 21 R16).</summary>
    public static ActivityText SurveyCancelled(string no) => new($"تم إلغاء القياس {no}", $"Survey {no} cancelled");

    /// <summary>A quote made from a site survey (spec 21 R14).</summary>
    public static ActivityText QuoteFromSurvey(string quoteNo, string surveyNo) =>
        new($"عرض سعر جديد {quoteNo} من القياس {surveyNo}", $"New quote {quoteNo} from survey {surveyNo}");

    /// <summary>A contact with the customer about a quote (spec 22 R2); the note is optional.</summary>
    public static ActivityText QuoteContacted(string customer, string quoteNo, string? note) =>
        string.IsNullOrWhiteSpace(note)
            ? new($"تواصل مع {customer} بخصوص {quoteNo}", $"Contacted {customer} about {quoteNo}")
            : new($"تواصل مع {customer} بخصوص {quoteNo} — {note.Trim()}", $"Contacted {customer} about {quoteNo} — {note.Trim()}");

    /// <summary>A WhatsApp reminder was queued for the customer of a quote (spec 22 R9).</summary>
    public static ActivityText QuoteReminderSent(string quoteNo) => new($"تذكير واتساب {quoteNo}", $"WhatsApp reminder {quoteNo}");
    /// <summary>A service ticket was opened for a door or an order (spec 19, a customer request or the office).</summary>
    public static ActivityText ServiceTicketCreated(string no, string orderNo) =>
        new($"طلب صيانة جديد {no} للطلب {orderNo}", $"New service request {no} for order {orderNo}");

    /// <summary>A service visit was scheduled (spec 19 R12).</summary>
    public static ActivityText ServiceTicketScheduled(string no, DateOnly date) =>
        new($"تمت جدولة زيارة الصيانة {no} في {date:yyyy-MM-dd}", $"Service visit {no} scheduled on {date:yyyy-MM-dd}");

    /// <summary>A service ticket was completed (spec 19 R11).</summary>
    public static ActivityText ServiceTicketDone(string no) => new($"تم إنجاز طلب الصيانة {no}", $"Service request {no} completed");

    /// <summary>A service ticket was closed without a visit (spec 19 R13).</summary>
    public static ActivityText ServiceTicketClosed(string no) => new($"تم إغلاق طلب الصيانة {no}", $"Service request {no} closed");

    /// <summary>A technician wrote a field note on a job (spec 17 R7); the note is cut to 120 characters in the line.</summary>
    public static ActivityText FieldNoteOnJob(string orderNo, string author, string text) =>
        new($"ملاحظة ميدانية من {author} على مهمة الطلب {orderNo}: {Cut(text)}", $"Field note by {author} on the job of order {orderNo}: {Cut(text)}");

    /// <summary>A technician wrote a field note on a service visit (spec 17 R7).</summary>
    public static ActivityText FieldNoteOnVisit(string ticketNo, string author, string text) =>
        new($"ملاحظة ميدانية من {author} على زيارة الصيانة {ticketNo}: {Cut(text)}", $"Field note by {author} on service visit {ticketNo}: {Cut(text)}");

    private static string Cut(string text) => text.Length <= 120 ? text : text[..119] + "…";

    /// <summary>Money as the front end shows it: three decimals, then the currency.</summary>
    public static string Money(decimal amount, string currency) =>
        $"{amount.ToString("0.000", CultureInfo.InvariantCulture)} {currency}";
}
