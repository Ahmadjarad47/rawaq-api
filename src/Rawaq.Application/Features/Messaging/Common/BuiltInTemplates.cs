using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>The templates of part 18 (spec 18 section 6): the free-text <c>general</c> message and the <c>digest-email</c> of the morning digest.</summary>
internal sealed class BuiltInTemplates : IMessageTemplateSource
{
    public const string General = "general";
    public const string DigestEmail = "digest-email";

    public IEnumerable<TemplateDefinition> Templates =>
    [
        new(
            General, 18,
            new LocalizedText("رسالة عامة للعميل", "General customer message"),
            new LocalizedText("مرحبا {customerName}، {text} — {companyName}", "Hello {customerName}, {text} — {companyName}"),
            ["customerName", "text", "companyName"],
            new LocalizedText("رسالة من {companyName}", "A message from {companyName}")),
        new(
            DigestEmail, 18,
            new LocalizedText("إيميل ملخص الصبح", "Morning digest e-mail"),
            new LocalizedText("{summary}", "{summary}"),
            ["day", "summary"],
            new LocalizedText("ملخص اليوم — {day}", "Today's digest — {day}")),
    ];
}
