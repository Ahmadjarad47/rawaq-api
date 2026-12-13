using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>The message template of part 25 (spec 25 section 6): the short, personal request to rate the installation, Arabic and English. An admin's edit in the templates screen is never overwritten at start-up (spec 18 R6).</summary>
internal sealed class ReviewTemplates : IMessageTemplateSource
{
    public const string Request = "reviews-request";

    public IEnumerable<TemplateDefinition> Templates =>
    [
        new(
            Request, 25,
            new LocalizedText("طلب تقييم بعد التركيب", "Post-installation review request"),
            new LocalizedText(
                "أهلاً {customerName}، شكراً لاختيارك {companyName}. كيف كانت تجربة التركيب؟ قيّمنا بدقيقة: {link}",
                "Hello {customerName}, thank you for choosing {companyName}. How was your installation? Rate us in a minute: {link}"),
            ["customerName", "link", "companyName"]),
    ];
}
