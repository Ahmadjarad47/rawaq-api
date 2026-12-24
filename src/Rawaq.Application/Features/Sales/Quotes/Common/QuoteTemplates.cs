using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>The message template of part 22 (spec 22 section 6): the WhatsApp reminder of an open quote.</summary>
internal sealed class QuoteTemplates : IMessageTemplateSource
{
    public const string Reminder = "quote-reminder";

    public IEnumerable<TemplateDefinition> Templates =>
    [
        new(
            Reminder, 22,
            new LocalizedText("تذكير بعرض سعر", "Quote reminder"),
            new LocalizedText(
                "مرحبا {customerName}، بنذكّرك بعرض السعر {quoteNo} من {companyName} (عدد الأبواب: {doorCount}) بقيمة {total} د.ك، صالح لتاريخ {validUntil}. لأي سؤال أو لتأكيد الطلب: {contactPhone}",
                "Hello {customerName}, a reminder of quote {quoteNo} from {companyName} (doors: {doorCount}) worth KWD {total}, valid until {validUntil}. For questions or to confirm the order: {contactPhone}"),
            ["customerName", "quoteNo", "total", "doorCount", "validUntil", "companyName", "contactPhone"]),
    ];
}
