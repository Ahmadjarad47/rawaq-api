using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Aftersales.Maintenance;

/// <summary>The message templates of part 19 (spec 19 section 7): the periodic maintenance reminder, Arabic and English. An admin's edit in the templates screen is never overwritten at start-up (spec 18 R6).</summary>
internal sealed class AftersalesTemplates : IMessageTemplateSource
{
    public const string MaintenanceReminder = "aftersales-maintenance-reminder";

    public IEnumerable<TemplateDefinition> Templates =>
    [
        new(
            MaintenanceReminder, 19,
            new LocalizedText("تذكير الصيانة الدورية", "Periodic maintenance reminder"),
            new LocalizedText(
                "مرحبا {customerName}، حان موعد الصيانة الدورية لأبواب طلبك ({doorCount}). لمعرفة حالة الضمان أو طلب زيارة: {link} — {companyName}",
                "Hello {customerName}, it is time for the periodic maintenance of the doors of your order ({doorCount}). Check your warranty or request a visit: {link} — {companyName}"),
            ["customerName", "doorCount", "link", "companyName"]),
    ];
}
