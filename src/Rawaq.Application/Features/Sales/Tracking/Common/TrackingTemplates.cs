using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>The message templates of part 27 (spec 27 section 6.1), Arabic and English. An admin's edit in the templates screen is never overwritten at start-up (spec 18 R6).</summary>
internal sealed class TrackingTemplates : IMessageTemplateSource
{
    public const string Link = "tracking-link";
    public const string Production = "tracking-production";
    public const string Quality = "tracking-quality";
    public const string Ready = "tracking-ready";
    public const string Delivery = "tracking-delivery";
    public const string Installation = "tracking-installation";
    public const string Delivered = "tracking-delivered";
    public const string Installed = "tracking-installed";

    /// <summary>Part 27 addendum: the message a customer gets when a quote request arrives from the site (the reference number and the tracking link); e-mail when possible.</summary>
    public const string QuoteReceived = "tracking-quote-received";

    /// <summary>The answer to a message from the contact page: we have it and will reply. No order, no tracking link (so not under <see cref="Prefix"/>).</summary>
    public const string InquiryReceived = "inquiry-received";

    /// <summary>Every tracking template starts with this (the order page lists the tracking messages by it).</summary>
    public const string Prefix = "tracking-";

    public IEnumerable<TemplateDefinition> Templates =>
    [
        new(
            Link, 27,
            new LocalizedText("رابط تتبّع الطلب", "Order tracking link"),
            new LocalizedText(
                "أهلاً {customerName}، تمّ تأكيد طلبك {orderNo} لدى {companyName}. تابع مراحل طلبك وموعد التسليم من هنا: {link}",
                "Hello {customerName}, your order {orderNo} at {companyName} is confirmed. Follow its progress and delivery date here: {link}"),
            ["customerName", "orderNo", "link", "companyName"],
            new LocalizedText("تمّ تأكيد طلبك {orderNo} — {companyName}", "Your order {orderNo} is confirmed — {companyName}")),
        new(
            Production, 27,
            new LocalizedText("بدأ الإنتاج", "Production started"),
            new LocalizedText(
                "أهلاً {customerName}، بدأنا تصنيع أبواب طلبك {orderNo}. فريق المصنع يجهّز الآن الأبواب حسب المقاسات والألوان التي اخترتها، وبعدها تنتقل إلى فحص الجودة. تابع طلبك من هنا: {link}",
                "Hello {customerName}, we started making the doors of your order {orderNo}. The factory team is preparing them in the sizes and colours you chose, and the quality check comes next. Follow your order here: {link}"),
            ["customerName", "orderNo", "link", "companyName"],
            new LocalizedText("بدأنا تصنيع طلبك {orderNo} — {companyName}", "Your order {orderNo} is in production — {companyName}")),
        new(
            Quality, 27,
            new LocalizedText("فحص الجودة", "Quality check"),
            new LocalizedText(
                "أهلاً {customerName}، انتهى تصنيع أبواب طلبك {orderNo} وهي الآن في فحص الجودة. نراجع المقاسات والتشطيب والإكسسوارات قبل اعتماد كل باب للتسليم. تابع طلبك من هنا: {link}",
                "Hello {customerName}, the doors of your order {orderNo} are made and now in quality check. We review the sizes, the finish and the accessories before each door is approved for delivery. Follow your order here: {link}"),
            ["customerName", "orderNo", "link", "companyName"],
            new LocalizedText("طلبك {orderNo} في فحص الجودة — {companyName}", "Your order {orderNo} is in quality check — {companyName}")),
        new(
            Ready, 27,
            new LocalizedText("الطلب جاهز", "Order ready"),
            new LocalizedText(
                "أهلاً {customerName}، طلبك {orderNo} أصبح جاهزاً، وسنتواصل معك لتحديد موعد التوصيل. التفاصيل: {link}",
                "Hello {customerName}, your order {orderNo} is ready and we will call you to book the delivery. Details: {link}"),
            ["customerName", "orderNo", "link", "companyName"],
            new LocalizedText("طلبك {orderNo} جاهز للتسليم — {companyName}", "Your order {orderNo} is ready — {companyName}")),
        new(
            Delivery, 27,
            new LocalizedText("موعد التوصيل", "Delivery booked"),
            new LocalizedText(
                "أهلاً {customerName}، موعد توصيل طلبك {orderNo}: {date} {window} مع فريق {teamName}. للمتابعة: {link}",
                "Hello {customerName}, your order {orderNo} will be delivered on {date} ({window}) by the {teamName} team. Follow it here: {link}"),
            ["customerName", "orderNo", "date", "window", "teamName", "link", "companyName"],
            new LocalizedText("موعد توصيل طلبك {orderNo}: {date}", "Delivery of your order {orderNo}: {date}")),
        new(
            Installation, 27,
            new LocalizedText("موعد التركيب", "Installation booked"),
            new LocalizedText(
                "أهلاً {customerName}، موعد تركيب أبواب طلبك {orderNo}: {date} {window} مع فريق {teamName}. للمتابعة: {link}",
                "Hello {customerName}, the doors of your order {orderNo} will be installed on {date} ({window}) by the {teamName} team. Follow it here: {link}"),
            ["customerName", "orderNo", "date", "window", "teamName", "link", "companyName"],
            new LocalizedText("موعد تركيب طلبك {orderNo}: {date}", "Installation of your order {orderNo}: {date}")),
        new(
            Delivered, 27,
            new LocalizedText("تم التسليم", "Doors delivered"),
            new LocalizedText(
                "أهلاً {customerName}، تمّ تسليم أبواب طلبك {orderNo}. الخطوة التالية هي التركيب، وسنتواصل معك لتأكيد الموعد. تابع طلبك من هنا: {link}",
                "Hello {customerName}, the doors of your order {orderNo} were delivered. Installation is next, and we will contact you to confirm the time. Follow your order here: {link}"),
            ["customerName", "orderNo", "link", "companyName"],
            new LocalizedText("تم تسليم طلبك {orderNo} — {companyName}", "Your order {orderNo} was delivered — {companyName}")),
        new(
            Installed, 27,
            new LocalizedText("تم التركيب", "Doors installed"),
            new LocalizedText(
                "أهلاً {customerName}، تمّ تركيب أبواب طلبك {orderNo}. الضمان وطلب الصيانة من هنا: {link}. شكراً لثقتك بـ {companyName}.",
                "Hello {customerName}, the doors of your order {orderNo} are installed. Warranty and service requests here: {link}. Thank you for choosing {companyName}."),
            ["customerName", "orderNo", "link", "companyName"],
            new LocalizedText("تم تركيب أبواب طلبك {orderNo} — {companyName}", "Your doors are installed: order {orderNo} — {companyName}")),
        new(
            QuoteReceived, 27,
            new LocalizedText("استلام طلب من الموقع", "Request received"),
            new LocalizedText(
                "أهلاً {customerName}، استلمنا طلبك رقم {quoteNo} في {companyName}. سيتواصل معك فريق المبيعات لتأكيد العرض، وتقدر تتابع طلبك خطوة بخطوة من هنا: {link}",
                "Hello {customerName}, we received your request {quoteNo} at {companyName}. Our sales team will contact you to confirm the offer, and you can follow your order step by step here: {link}"),
            ["customerName", "quoteNo", "link", "companyName"],
            new LocalizedText("استلمنا طلبك {quoteNo} — {companyName}", "We received your request {quoteNo} — {companyName}")),
        new(
            InquiryReceived, 27,
            new LocalizedText("استلام رسالة من الموقع", "Contact message received"),
            new LocalizedText(
                "أهلاً {customerName}، وصلتنا رسالتك. سيقرأها فريق {companyName} ويتواصل معك قريباً.",
                "Hello {customerName}, we got your message. The {companyName} team will read it and get back to you soon."),
            ["customerName", "companyName"],
            new LocalizedText("وصلتنا رسالتك — {companyName}", "We got your message — {companyName}")),
    ];
}
