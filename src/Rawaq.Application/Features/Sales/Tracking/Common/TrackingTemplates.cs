using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>The message templates of part 27 (spec 27 section 6.1), Arabic and English. An admin's edit in the templates screen is never overwritten at start-up (spec 18 R6).</summary>
internal sealed class TrackingTemplates : IMessageTemplateSource
{
    public const string Link = "tracking-link";
    public const string Ready = "tracking-ready";
    public const string Delivery = "tracking-delivery";
    public const string Installation = "tracking-installation";
    public const string Installed = "tracking-installed";

    /// <summary>Part 27 addendum: the message a customer gets when a quote request arrives from the site (the reference number and the tracking link); e-mail when possible.</summary>
    public const string QuoteReceived = "tracking-quote-received";

    /// <summary>Every tracking template starts with this (the order page lists the tracking messages by it).</summary>
    public const string Prefix = "tracking-";

    public IEnumerable<TemplateDefinition> Templates =>
    [
        new(
            Link, 27,
            new LocalizedText("رابط تتبّع الطلب", "Order tracking link"),
            new LocalizedText(
                "أهلاً {customerName}، استلمنا طلبك {orderNo} من {companyName}. تابع مراحل طلبك وموعد التسليم من هنا: {link}",
                "Hello {customerName}, we received your order {orderNo} at {companyName}. Follow its progress and delivery date here: {link}"),
            ["customerName", "orderNo", "link", "companyName"]),
        new(
            Ready, 27,
            new LocalizedText("الطلب جاهز", "Order ready"),
            new LocalizedText(
                "أهلاً {customerName}، طلبك {orderNo} أصبح جاهزاً، وسنتواصل معك لتحديد موعد التوصيل. التفاصيل: {link}",
                "Hello {customerName}, your order {orderNo} is ready and we will call you to book the delivery. Details: {link}"),
            ["customerName", "orderNo", "link", "companyName"]),
        new(
            Delivery, 27,
            new LocalizedText("موعد التوصيل", "Delivery booked"),
            new LocalizedText(
                "أهلاً {customerName}، موعد توصيل طلبك {orderNo}: {date} {window} مع فريق {teamName}. للمتابعة: {link}",
                "Hello {customerName}, your order {orderNo} will be delivered on {date} ({window}) by the {teamName} team. Follow it here: {link}"),
            ["customerName", "orderNo", "date", "window", "teamName", "link", "companyName"]),
        new(
            Installation, 27,
            new LocalizedText("موعد التركيب", "Installation booked"),
            new LocalizedText(
                "أهلاً {customerName}، موعد تركيب أبواب طلبك {orderNo}: {date} {window} مع فريق {teamName}. للمتابعة: {link}",
                "Hello {customerName}, the doors of your order {orderNo} will be installed on {date} ({window}) by the {teamName} team. Follow it here: {link}"),
            ["customerName", "orderNo", "date", "window", "teamName", "link", "companyName"]),
        new(
            Installed, 27,
            new LocalizedText("تم التركيب", "Doors installed"),
            new LocalizedText(
                "أهلاً {customerName}، تمّ تركيب أبواب طلبك {orderNo}. الضمان وطلب الصيانة من هنا: {link}. شكراً لثقتك بـ {companyName}.",
                "Hello {customerName}, the doors of your order {orderNo} are installed. Warranty and service requests here: {link}. Thank you for choosing {companyName}."),
            ["customerName", "orderNo", "link", "companyName"]),
        new(
            QuoteReceived, 27,
            new LocalizedText("استلام طلب من الموقع", "Request received"),
            new LocalizedText(
                "أهلاً {customerName}، استلمنا طلبك رقم {quoteNo} في {companyName}. سيتواصل معك فريق المبيعات لتأكيد العرض، وتقدر تتابع طلبك خطوة بخطوة من هنا: {link}",
                "Hello {customerName}, we received your request {quoteNo} at {companyName}. Our sales team will contact you to confirm the offer, and you can follow your order step by step here: {link}"),
            ["customerName", "quoteNo", "link", "companyName"],
            new LocalizedText("استلمنا طلبك {quoteNo} — {companyName}", "We received your request {quoteNo} — {companyName}")),
    ];
}
